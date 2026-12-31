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
public interface IDynamicDictionaryReplacer
{
    /// <summary>
    ///     Indicates whether the service is ready to use.
    /// </summary>
    bool IsReady { get; }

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
/// <param name="provider">The provider that supplies the glossary entries.</param>
public class AcDynamicDictionaryReplacer(IGlossaryProvider provider) : IDynamicDictionaryReplacer
{
    private readonly AhoCorasickDoubleArrayTrie<int> matcher = new(); // Create term cache

    private GlossaryInfo? selectedGlossary; // Selected Dictionary
    private Dictionary<string, string> termTranslations = []; // Create term translations

    /// <summary>
    ///     A service that provides dynamic glossary functionality.
    /// </summary>
    public bool IsReady { get; private set; }

    /// <summary>
    ///     Binds the dynamic glossary to the given glossary.
    /// </summary>
    /// <param name="glossary">The glossary whose entries are loaded into the replacer.</param>
    /// <returns>A task that completes when the glossary has been loaded and the replacer state updated.</returns>
    public async Task Bind(GlossaryInfo glossary)
    {
        try
        {
            if (IsReady && IsSameGlossary(glossary))
                return; // The same file has not changed since it was read

            await LoadTerms(glossary);
            selectedGlossary = glossary; // Set current glossary
            IsReady = true; // Set ready
        }
        catch (Exception e)
        {
            Log.Error(e, "Error binding dynamic glossary"); // Log error
            selectedGlossary = null; // Clear current glossary
            termTranslations.Clear(); // Clear term translations
            IsReady = false; // Set not ready
        }
    }

    /// <summary>
    ///     Replaces all matches in the given text with their corresponding translations from the dynamic glossary.
    /// </summary>
    /// <param name="text">The text in which glossary terms are replaced.</param>
    /// <returns>
    ///     The text with each matched term wrapped in dictionary markup, or the original text when nothing can be
    ///     replaced.
    /// </returns>
    public string Replace(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || termTranslations.Count == 0)
            return text; // Return original text if it's empty or if there are no entries

        var hits = FindAndSortMatches(text, matcher); // Find and sort matches
        hits = FilterValidHits(hits, text.Length); // Filter out invalid hits
        return ReplaceMatches(text, hits, termTranslations); // Replace matches with translations
    }

    /// <summary>
    ///     Loads the entries of the given glossary into the term translation cache and builds the term cache.
    /// </summary>
    /// <param name="glossary">The glossary whose entries are loaded.</param>
    private async Task LoadTerms(GlossaryInfo glossary)
    {
        termTranslations = (await provider.GetEntries(glossary))
            .AsParallel().Where(IsValidEntry)
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.OrdinalIgnoreCase);
        var terms = termTranslations.ToDictionary(kvp => kvp.Key, _ => 0); // Create term list
        await Task.Run(() => matcher.Build(terms)).ConfigureAwait(false); // Build term cache
    }

    /// <summary>
    ///     Determines whether the given glossary entry has both a non-empty term and translation.
    /// </summary>
    /// <param name="x">The glossary entry to validate.</param>
    /// <returns><c>true</c> if both key and value are not empty or whitespace; otherwise, <c>false</c>.</returns>
    private static bool IsValidEntry(KeyValuePair<string, string> x)
    {
        // An entry is usable only when both the term and its translation contain text
        return !string.IsNullOrWhiteSpace(x.Key) && !string.IsNullOrWhiteSpace(x.Value);
    }

    /// <summary>
    ///     Determines whether the given glossary is the same as the one currently bound.
    /// </summary>
    /// <param name="glossary">The glossary to compare with the currently bound glossary.</param>
    /// <returns><c>true</c> if the glossary path matches the current one (case-insensitive); otherwise, <c>false</c>.</returns>
    private bool IsSameGlossary(GlossaryInfo glossary)
    {
        // Compare paths case-insensitively because glossary files are identified by path
        return string.Equals(selectedGlossary?.Path, glossary.Path,
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Finds all matches in the given text and returns them sorted by position and length.
    /// </summary>
    /// <param name="text">The text to scan for glossary terms.</param>
    /// <param name="matcher">The term cache built from the current glossary.</param>
    /// <returns>The matches found in the text, ordered by position and length.</returns>
    private static List<AhoCorasickDoubleArrayTrie<int>.Hit> FindAndSortMatches(string text,
        AhoCorasickDoubleArrayTrie<int> matcher)
    {
        var hits = new List<AhoCorasickDoubleArrayTrie<int>.Hit>(); // Create list to store hits
        matcher.ParseText(text, hits.Add); // Find all hits
        return [.. SortHits(hits)]; // Sort hits
    }

    /// <summary>
    ///     Sorts the given hits by their position in ascending order, then by their length in descending order.
    /// </summary>
    /// <param name="allHits">The hits to sort.</param>
    /// <returns>The hits ordered by position and length.</returns>
    private static IOrderedEnumerable<AhoCorasickDoubleArrayTrie<int>.Hit> SortHits(
        List<AhoCorasickDoubleArrayTrie<int>.Hit> allHits)
    {
        // Prefer the longer match when several hits start at the same position
        return allHits
            .OrderBy(x => x.Begin)
            .ThenByDescending(x => x.Length);
    }

    /// <summary>
    ///     Filters out invalid hits from the given list of hits.
    /// </summary>
    /// <param name="hits">The sorted candidate hits.</param>
    /// <param name="textLength">The length of the text the hits refer to.</param>
    /// <returns>The non-overlapping hits in their original order.</returns>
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
    /// <param name="text">The original text.</param>
    /// <param name="hits">The non-overlapping matches to replace.</param>
    /// <param name="entries">The term-to-translation lookup built from the glossary.</param>
    /// <returns>The text with each match replaced by its dictionary markup.</returns>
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
            var phrase = text.AsSpan(hit.Begin, hit.Length).ToString();
            stringBuilder.Append(CreateDynamicDictionaryTag(phrase, entries[phrase]));

            currentPos = hit.End; // Update current position
        }

        if (currentPos < text.Length)
            stringBuilder.Append(text.AsSpan(currentPos)); // Append text after last match

        return stringBuilder.ToString();
    }

    /// <summary>
    ///     Creates the Microsoft Translator dictionary tag that pins the translation of the given phrase.
    /// </summary>
    /// <param name="phrase">The matched phrase to pin.</param>
    /// <param name="translation">The translation the phrase should receive.</param>
    /// <returns>The escaped <c>&lt;mstrans:dictionary&gt;</c> tag.</returns>
    private static string CreateDynamicDictionaryTag(string phrase, string translation)
    {
        // Escape both parts so the generated markup stays well-formed XML
        var escapedTranslation = SecurityElement.Escape(translation);
        var escapedPhrase = SecurityElement.Escape(phrase);
        return $"<mstrans:dictionary translation=\"{escapedTranslation}\">{escapedPhrase}</mstrans:dictionary>";
    }
}