using System.Globalization;

namespace Witcher3StringEditor.Contracts.Glossaries;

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