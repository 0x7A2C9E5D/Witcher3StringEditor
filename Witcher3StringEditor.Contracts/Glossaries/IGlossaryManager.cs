using System.Globalization;

namespace Witcher3StringEditor.Contracts.Glossaries;

/// <summary>
///     Manages the glossaries registered in the application.
/// </summary>
public interface IGlossaryManager
{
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
    void Remove(GlossaryInfo glossary);

    /// <summary>
    ///     Finds all glossaries matching the specified language.
    /// </summary>
    IEnumerable<GlossaryInfo> Find(CultureInfo? language);
}