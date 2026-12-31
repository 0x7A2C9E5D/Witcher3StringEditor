using System.Globalization;
using Serilog;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Glossaries;

/// <summary>
///     Manages the glossaries registered in the application.
/// </summary>
public interface IGlossaryManager
{
    /// <summary>
    ///     Loads the glossaries from the glossary directory.
    /// </summary>
    /// <returns>A task that completes when the glossaries are loaded.</returns>
    /// <remarks>
    ///     The load starts on the first call and later calls wait for the same task, so a caller can
    ///     await it instead of blocking a thread until the directory has been read.
    /// </remarks>
    Task InitializeAsync();

    /// <summary>
    ///     Imports a glossary from a file, replacing any glossary stored under the same file name.
    /// </summary>
    Task<GlossaryInfo?> Import(string filePath);

    /// <summary>
    ///     Determines whether a glossary with the same file name is already registered.
    /// </summary>
    /// <param name="filePath">The path of the glossary file being imported.</param>
    /// <returns><c>true</c> when importing would overwrite an existing glossary.</returns>
    bool ContainsDuplicate(string filePath);

    /// <summary>
    ///     Removes the specified glossary.
    /// </summary>
    /// <param name="glossary">The glossary to remove.</param>
    /// <returns><c>true</c> when the glossary was removed, <c>false</c> when its file could not be deleted.</returns>
    bool Remove(GlossaryInfo glossary);

    /// <summary>
    ///     Finds all glossaries matching the specified language.
    /// </summary>
    IEnumerable<GlossaryInfo> Find(CultureInfo? language);
}

/// <summary>
///     Dictionary manager
/// </summary>
public class GlossaryManager : IGlossaryManager
{
    private readonly ICultureResolver cultureResolver; // Culture resolver

    private readonly List<GlossaryInfo> glossaries = []; // Glossaries

    private readonly IGlossaryProvider glossaryProvider; // Glossary provider

    private readonly Lazy<Task> initialization; // The load that fills the collection

    /// <summary>
    ///     Dictionary service
    /// </summary>
    /// <param name="cultureResolver">The resolver that matches a language against the glossaries.</param>
    /// <param name="provider">The provider that parses the glossary files.</param>
    /// <remarks>
    ///     The directory is read on the first call to <see cref="InitializeAsync" />, so constructing the
    ///     manager never blocks the caller and never awaits on its synchronization context.
    /// </remarks>
    public GlossaryManager(ICultureResolver cultureResolver, IGlossaryProvider provider)
    {
        this.cultureResolver = cultureResolver; // Culture resolver
        glossaryProvider = provider; // Glossary provider
        Directory.CreateDirectory(AppPaths.GlossaryDirectory); // Create glossary directory if it doesn't exist
        initialization = new Lazy<Task>(() =>
            LoadGlossariesAsync(AppPaths.GlossaryDirectory)); // Load on first use
    }

    /// <summary>
    ///     Loads the glossaries from the glossary directory.
    /// </summary>
    /// <returns>A task that completes when the glossaries are loaded.</returns>
    public Task InitializeAsync()
    {
        // Trigger the lazy loading of the glossary directory on first use
        return initialization.Value;
    }

    /// <summary>
    ///     Import glossary
    /// </summary>
    /// <param name="filePath">The path of the glossary file to import.</param>
    /// <returns>The imported glossary.</returns>
    public async Task<GlossaryInfo?> Import(string filePath)
    {
        // Copy the file into the glossary directory and add it to the collection
        return await CopyAndRegisterGlossary(filePath);
    }

    /// <summary>
    ///     Check whether a glossary with the same file name is already registered
    /// </summary>
    /// <param name="filePath">The path of the glossary file being imported.</param>
    /// <returns><c>true</c> when importing would overwrite an existing glossary.</returns>
    public bool ContainsDuplicate(string filePath)
    {
        // A duplicate exists when another glossary uses the same file name
        return FindDuplicates(filePath).Count != 0;
    }

    /// <summary>
    ///     Remove glossary
    /// </summary>
    /// <param name="glossary">The glossary to remove.</param>
    /// <returns><c>true</c> when the glossary was removed, <c>false</c> when its file could not be deleted.</returns>
    /// <remarks>
    ///     The record is kept when the file cannot be deleted, because a glossary that comes back on the
    ///     next start would otherwise be missing from the list for the rest of the session.
    /// </remarks>
    public bool Remove(GlossaryInfo glossary)
    {
        if (!glossaries.Contains(glossary)) return false; // Not found

        try
        {
            File.Delete(glossary.Path); // Delete the file
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to remove glossary file: {Path}", glossary.Path);
            return false;
        }

        glossaries.Remove(glossary); // Remove from collection
        Log.Information("Removed glossary: {Path}", glossary.Path);
        return true;
    }

    /// <summary>
    ///     Find glossaries
    /// </summary>
    /// <param name="language">The target language, or <c>null</c> to match every glossary.</param>
    /// <returns>The glossaries that translate into the language.</returns>
    public IEnumerable<GlossaryInfo> Find(CultureInfo? language)
    {
        if (language is null) return glossaries; // If no language specified, return all glossaries

        // Find the single best matching target language
        var languages = glossaries.Select(x => x.TargetLanguage).ToList();
        var matchedLanguage = cultureResolver.Match(language, languages);

        return matchedLanguage is null
            ? []
            : glossaries.Where(d => Equals(d.TargetLanguage, matchedLanguage));
    }

    /// <summary>
    ///     Find glossaries registered under the same file name
    /// </summary>
    /// <param name="filePath">The path whose file name is compared against the registered glossaries.</param>
    /// <returns>The registered glossaries that share the same file name.</returns>
    private List<GlossaryInfo> FindDuplicates(string filePath)
    {
        // Compare file names case-insensitively, ignoring their directories
        var fileName = Path.GetFileName(filePath);
        return
        [
            .. glossaries.Where(x =>
                string.Equals(Path.GetFileName(x.Path), fileName, StringComparison.OrdinalIgnoreCase))
        ];
    }

    /// <summary>
    ///     Removes glossaries registered under the same file name, so that importing overwrites them
    /// </summary>
    /// <param name="filePath">The path whose file name identifies the glossaries to remove.</param>
    private void RemoveDuplicates(string filePath)
    {
        // Drop existing records with the same file name so the new import replaces them
        FindDuplicates(filePath).ForEach(x => glossaries.Remove(x));
    }

    /// <summary>
    ///     Copies the glossary file and registers it in the collection.
    /// </summary>
    /// <param name="filePath">The source file path.</param>
    /// <returns>The newly imported glossary info.</returns>
    /// <remarks>
    ///     The file is parsed and copied before any record is touched, so a failed import leaves the
    ///     glossary that is stored under the same file name registered as it was.
    /// </remarks>
    private async Task<GlossaryInfo> CopyAndRegisterGlossary(string filePath)
    {
        // Parse and copy the glossary file
        var fileName = Path.GetFileName(filePath);
        var glossaryInfo = await glossaryProvider.GetGlossaryInfo(filePath);
        var destFileName = Path.Combine(AppPaths.GlossaryDirectory, fileName);
        if (!IsSamePath(filePath, destFileName))
            File.Copy(filePath, destFileName, true); // A glossary of the directory is used as it is

        // Replace the glossary stored under the same file name
        RemoveDuplicates(filePath);
        var newDictionaryInfo = glossaryInfo with { Path = destFileName };
        glossaries.Add(newDictionaryInfo);

        Log.Information("Imported glossary: {Path}", destFileName);
        return newDictionaryInfo;
    }

    /// <summary>
    ///     Tells whether two paths name the same file.
    /// </summary>
    /// <param name="left">The first path.</param>
    /// <param name="right">The second path.</param>
    /// <returns><c>true</c> when both paths resolve to the same file.</returns>
    private static bool IsSamePath(string left, string right)
    {
        // Resolve both paths to full paths and compare them case-insensitively
        return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right),
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Reads every glossary file of a directory into the collection.
    /// </summary>
    /// <param name="path">The directory that holds the glossary files.</param>
    private async Task LoadGlossariesAsync(string path)
    {
        var dictionaryFiles = Directory.GetFiles(path)
            .Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToArray(); // Get glossary files

        foreach (var glossaryFile in dictionaryFiles)
            try
            {
                var glossaryInfo = await glossaryProvider.GetGlossaryInfo(glossaryFile)
                    .ConfigureAwait(false); // Get glossary info
                glossaries.Add(glossaryInfo); // Add to collection
            }
            catch (Exception e)
            {
                Log.Error(e, "Failed to load glossary file: {Path}",
                    glossaryFile); // Log error if failed to load glossary file
            }
    }
}