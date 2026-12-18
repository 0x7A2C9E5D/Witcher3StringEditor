using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using NReco.Text;
using Serilog;
using Witcher3StringEditor.Contracts.Glossaries;

namespace Witcher3StringEditor.Translators;

/// <summary>
///     A service that provides dynamic glossary functionality.
/// </summary>
/// <remarks>
///     The replacement syntax is specific to Microsoft Translator. This service is an implementation detail of
///     glossary support, not the glossary contract itself.
/// </remarks>
internal interface IDynamicDictionaryReplacer
{
    /// <summary>
    ///     Indicates whether the service is ready to use.
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    ///     The currently selected glossary.
    /// </summary>
    GlossaryInfo? CurrentDictionary { get; }

    /// <summary>
    ///     Binds the service to the specified glossary.
    /// </summary>
    Task Bind(GlossaryInfo glossary);

    /// <summary>
    ///     Replaces the specified text with the corresponding translation.
    /// </summary>
    string Replace(string text);
}

/// <summary>
///     A service that provides dynamic glossary functionality.
/// </summary>
/// <param name="provider"></param>
internal class AcDynamicDictionaryReplacer(IGlossaryProvider provider) : IDynamicDictionaryReplacer
{
    private readonly AhoCorasickDoubleArrayTrie<int> matcher = new(); // Create term cache
    private Dictionary<string, string> entries = []; // Create entries
    private DateTime entriesStamp; // The write time of the file the entries were read from

    /// <summary>
    ///     A service that provides dynamic glossary functionality.
    /// </summary>
    public bool IsReady { get; private set; }

    /// <summary>
    ///     A service that provides dynamic glossary functionality.
    /// </summary>
    public GlossaryInfo? CurrentDictionary { get; private set; }

    /// <summary>
    ///     Binds the dynamic glossary to the given glossary.
    /// </summary>
    /// <param name="glossary"></param>
    /// <returns></returns>
    public async Task Bind(GlossaryInfo glossary)
    {
        try
        {
            var stamp = GetWriteTime(glossary);
            if (IsReady && string.Equals(CurrentDictionary?.Path, glossary.Path,
                    StringComparison.OrdinalIgnoreCase) && stamp == entriesStamp)
                return; // The same file has not changed since it was read

            var rawEntries
                = await provider.GetEntries(glossary);
            entries = rawEntries
                .AsParallel()
                .Where(x => !string.IsNullOrWhiteSpace(x.Key) && !string.IsNullOrWhiteSpace(x.Value))
                .ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value,
                    StringComparer.OrdinalIgnoreCase
                );
            var terms = entries.ToDictionary(kvp => kvp.Key, _ => 0); // Create term list
            await Task.Run(() => matcher.Build(terms)).ConfigureAwait(false); // Build term cache
            CurrentDictionary = glossary; // Set current glossary
            entriesStamp = stamp; // Remember the file the entries came from
            IsReady = true; // Set ready
        }
        catch (Exception e)
        {
            Log.Error(e, "Error binding dynamic glossary"); // Log error
            CurrentDictionary = null; // Clear current glossary
            entries.Clear(); // Clear entries
            IsReady = false; // Set not ready
        }
    }

    /// <summary>
    ///     Reads the write time of the file a glossary is stored in.
    /// </summary>
    /// <param name="glossary">The glossary to check.</param>
    /// <returns>The write time in UTC, or <see cref="DateTime.MinValue" /> when the file is missing.</returns>
    private static DateTime GetWriteTime(GlossaryInfo glossary)
    {
        return File.Exists(glossary.Path) ? File.GetLastWriteTimeUtc(glossary.Path) : DateTime.MinValue;
    }

    /// <summary>
    ///     Replaces all matches in the given text with their corresponding translations from the dynamic glossary.
    /// </summary>
    /// <param name="text"></param>
    /// <returns></returns>
    public string Replace(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || entries.Count == 0)
            return text; // Return original text if it's empty or if there are no entries

        var hits = FindAndSortMatches(text, matcher); // Find and sort matches
        hits = FilterValidHits(hits, text.Length); // Filter out invalid hits
        return ReplaceMatches(text, hits, entries); // Replace matches with translations
    }

    /// <summary>
    ///     Finds all matches in the given text and returns them sorted by position and length.
    /// </summary>
    /// <param name="text"></param>
    /// <param name="matcher"></param>
    /// <returns></returns>
    private static List<AhoCorasickDoubleArrayTrie<int>.Hit> FindAndSortMatches(string text,
        AhoCorasickDoubleArrayTrie<int> matcher)
    {
        var allHits = new List<AhoCorasickDoubleArrayTrie<int>.Hit>(); // Create list to store hits

        matcher.ParseText(text, allHits.Add); // Find all hits

        return
        [
            .. allHits
                .OrderBy(x => x.Begin)
                .ThenByDescending(x => x.Length)
        ]; // Sort hits
    }

    /// <summary>
    ///     Filters out invalid hits from the given list of hits.
    /// </summary>
    /// <param name="hits"></param>
    /// <param name="textLength"></param>
    /// <returns></returns>
    private static List<AhoCorasickDoubleArrayTrie<int>.Hit> FilterValidHits(
        IReadOnlyList<AhoCorasickDoubleArrayTrie<int>.Hit> hits, int textLength)
    {
        var occupied = new bool[textLength]; // Create boolean array to mark occupied characters

        var validHits = new List<AhoCorasickDoubleArrayTrie<int>.Hit>(); // Create list to store valid hits
        foreach (var hit in hits) // Iterate through hits
        {
            var slice = occupied.AsSpan(hit.Begin, hit.Length); // Get slice of occupied array
            if (slice.Contains(true)) continue; // Skip hits that overlap
            slice.Fill(true); // Mark characters as occupied
            validHits.Add(hit); // Add hit
        }

        return validHits; // Return valid hits
    }

    /// <summary>
    ///     Replaces all matches in the given text with their corresponding translations from the dynamic glossary.
    /// </summary>
    /// <param name="text"></param>
    /// <param name="hits"></param>
    /// <param name="entries"></param>
    /// <returns></returns>
    private static string ReplaceMatches(string text, List<AhoCorasickDoubleArrayTrie<int>.Hit> hits,
        Dictionary<string, string> entries)
    {
        var currentPos = 0; // Initialize current position
        var stringBuilder = new StringBuilder();

        foreach (var hit in hits)
        {
            // Append text before match
            if (hit.Begin > currentPos)
                stringBuilder.Append(text.AsSpan(currentPos, hit.Begin - currentPos));

            // Append match as the dynamic dictionary markup the translator understands
            var phraseSpan = text.AsSpan(hit.Begin, hit.Length);
            var phrase = phraseSpan.ToString();
            var translation = entries[phrase];
            stringBuilder.Append(CultureInfo.InvariantCulture,
                $"<mstrans:dictionary translation=\"{SecurityElement.Escape(translation)}\">{SecurityElement.Escape(phrase)}</mstrans:dictionary>");

            currentPos = hit.End; // Update current position
        }

        if (currentPos < text.Length)
            stringBuilder.Append(text.AsSpan(currentPos)); // Append text after last match

        return stringBuilder.ToString();
    }
}