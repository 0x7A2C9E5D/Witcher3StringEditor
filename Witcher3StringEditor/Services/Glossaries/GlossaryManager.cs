using System.Globalization;
using System.IO;
using Serilog;
using Witcher3StringEditor.Contracts.Glossaries;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Services.Glossaries;

/// <summary>
///     Dictionary manager
/// </summary>
internal class GlossaryManager : IGlossaryManager
{
    private readonly ICultureResolver cultureResolver; // Culture resolver

    private readonly List<GlossaryInfo> glossaries = []; // Glossaries

    private readonly IGlossaryProvider glossaryProvider; // Glossary provider

    /// <summary>
    ///     Dictionary service
    /// </summary>
    /// <param name="cultureResolver"></param>
    /// <param name="provider"></param>
    public GlossaryManager(ICultureResolver cultureResolver, IGlossaryProvider provider)
    {
        this.cultureResolver = cultureResolver; // Culture resolver
        glossaryProvider = provider; // Glossary provider
        Directory.CreateDirectory(AppPaths.GlossaryDirectory); // Create glossary directory if it doesn't exist
        LoadGlossariesFromDirectory(AppPaths.GlossaryDirectory); // Load glossaries from directory
    }

    /// <summary>
    ///     Import glossary
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    public async Task<GlossaryInfo?> Import(string filePath)
    {
        RemoveDuplicates(filePath); // Replace any glossary stored under the same file name

        return await CopyAndRegisterGlossary(filePath);
    }

    /// <summary>
    ///     Check whether a glossary with the same file name is already registered
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    public bool ContainsDuplicate(string filePath)
    {
        return FindDuplicates(filePath).Count != 0;
    }

    /// <summary>
    ///     Remove glossary
    /// </summary>
    /// <param name="glossary"></param>
    /// <exception cref="NotImplementedException"></exception>
    public void Remove(GlossaryInfo glossary)
    {
        if (!glossaries.Contains(glossary)) return; // Not found
        File.Delete(glossary.Path); // Delete the file
        glossaries.Remove(glossary); // Remove from collection
        Log.Information("Removed glossary: {Path}", glossary.Path);
    }

    /// <summary>
    ///     Find glossaries
    /// </summary>
    /// <param name="language"></param>
    /// <returns></returns>
    /// <exception cref="NotImplementedException"></exception>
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
    /// <param name="filePath"></param>
    /// <returns></returns>
    private List<GlossaryInfo> FindDuplicates(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        return [.. glossaries.Where(x => Path.GetFileName(x.Path) == fileName)];
    }

    /// <summary>
    ///     Removes glossaries registered under the same file name, so that importing overwrites them
    /// </summary>
    /// <param name="filePath"></param>
    private void RemoveDuplicates(string filePath)
    {
        FindDuplicates(filePath).ForEach(x => glossaries.Remove(x));
    }

    /// <summary>
    ///     Copies the glossary file and registers it in the collection.
    /// </summary>
    /// <param name="filePath">The source file path.</param>
    /// <returns>The newly imported glossary info.</returns>
    private async Task<GlossaryInfo> CopyAndRegisterGlossary(string filePath)
    {
        // Copy the glossary file
        var fileName = Path.GetFileName(filePath);
        var glossaryInfo = await glossaryProvider.GetGlossaryInfo(filePath);
        var destFileName = Path.Combine(AppPaths.GlossaryDirectory, fileName);
        File.Copy(filePath, destFileName, true);

        // Register the glossary
        var newDictionaryInfo = glossaryInfo with { Path = destFileName };
        glossaries.Add(newDictionaryInfo);

        Log.Information("Imported glossary: {Path}", destFileName);
        return newDictionaryInfo;
    }

    /// <summary>
    ///     Load glossaries from directory
    /// </summary>
    /// <param name="path"></param>
    private void LoadGlossariesFromDirectory(string path)
    {
        Task.Run(async () =>
        {
            var dictionaryFiles = Directory.GetFiles(path)
                .Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)).ToArray(); // Get glossary files
            foreach (var glossaryFile in dictionaryFiles)
                try
                {
                    var glossaryInfo =
                        await glossaryProvider.GetGlossaryInfo(glossaryFile); // Get glossary info
                    glossaries.Add(glossaryInfo); // Add to collection
                }
                catch (Exception e)
                {
                    Log.Error(e, "Failed to load glossary file: {Path}",
                        glossaryFile); // Log error if failed to load glossary file
                }
        }).ConfigureAwait(false);
    }
}