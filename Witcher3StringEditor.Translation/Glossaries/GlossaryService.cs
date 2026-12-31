using System.Globalization;

namespace Witcher3StringEditor.Glossaries;

/// <summary>
///     A service that reads and manages local glossary files.
/// </summary>
/// <remarks>
///     Dynamic replacement is a separate translation concern and is not part of this service.
/// </remarks>
public interface IGlossaryService : IGlossaryProvider, IGlossaryManager;

/// <summary>
///     A service that reads and manages local glossary files.
/// </summary>
/// <param name="provider">The provider that parses glossary files.</param>
/// <param name="glossaryManager">The manager that tracks the imported glossaries.</param>
public class GlossaryService(
    IGlossaryProvider provider,
    IGlossaryManager glossaryManager)
    : IGlossaryService
{
    /// <summary>
    ///     Loads the glossaries from the glossary directory.
    /// </summary>
    /// <returns>A task that completes when the glossaries are loaded.</returns>
    public Task InitializeAsync()
    {
        // Loading is owned by the manager, which scans the glossary directory
        return glossaryManager.InitializeAsync();
    }

    /// <summary>
    ///     Reads the header and the term count of a glossary file.
    /// </summary>
    /// <param name="filePath">The path of the glossary file.</param>
    /// <returns>The information of the glossary.</returns>
    public Task<GlossaryInfo> GetGlossaryInfo(string filePath)
    {
        // Parsing the glossary header is handled by the provider
        return provider.GetGlossaryInfo(filePath);
    }

    /// <summary>
    ///     Reads the entries of a glossary.
    /// </summary>
    /// <param name="glossary">The glossary whose entries are read.</param>
    /// <returns>The entries keyed by the source term.</returns>
    public Task<Dictionary<string, string>> GetEntries(GlossaryInfo glossary)
    {
        // Reading and parsing the entries is handled by the provider
        return provider.GetEntries(glossary);
    }

    /// <summary>
    ///     Copies a glossary file into the glossary directory and starts tracking it.
    /// </summary>
    /// <param name="filePath">The path of the file to import.</param>
    /// <returns>The imported glossary, or <c>null</c> when the import failed.</returns>
    public Task<GlossaryInfo?> Import(string filePath)
    {
        // Importing copies the file and registers it through the manager
        return glossaryManager.Import(filePath);
    }

    /// <summary>
    ///     Stops tracking a glossary and removes it from the glossary directory.
    /// </summary>
    /// <param name="glossary">The glossary to remove.</param>
    /// <returns><c>true</c> when the glossary was removed, <c>false</c> when its file could not be deleted.</returns>
    public bool Remove(GlossaryInfo glossary)
    {
        // Removal is handled by the manager, which also deletes the stored file
        return glossaryManager.Remove(glossary);
    }

    /// <summary>
    ///     Tells whether a file is already imported.
    /// </summary>
    /// <param name="filePath">The path of the file to check.</param>
    /// <returns><c>true</c> when the same glossary is imported already.</returns>
    public bool ContainsDuplicate(string filePath)
    {
        // Duplicate detection is delegated to the manager's registry
        return glossaryManager.ContainsDuplicate(filePath);
    }

    /// <summary>
    ///     Finds the glossaries usable for a target language.
    /// </summary>
    /// <param name="language">The target language, or <c>null</c> to match every glossary.</param>
    /// <returns>The glossaries that translate into the language.</returns>
    public IEnumerable<GlossaryInfo> Find(CultureInfo? language)
    {
        // Language matching is delegated to the manager
        return glossaryManager.Find(language);
    }
}