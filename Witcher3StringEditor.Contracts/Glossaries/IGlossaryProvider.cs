namespace Witcher3StringEditor.Contracts.Glossaries;

/// <summary>
///     A service that provides glossary information and entries.
/// </summary>
public interface IGlossaryProvider
{
    /// <summary>
    ///     Gets the glossary information for the specified file path.
    /// </summary>
    Task<GlossaryInfo> GetGlossaryInfo(string filePath);

    /// <summary>
    ///     Gets the entries for the specified glossary.
    /// </summary>
    Task<Dictionary<string, string>> GetEntries(GlossaryInfo glossary);
}