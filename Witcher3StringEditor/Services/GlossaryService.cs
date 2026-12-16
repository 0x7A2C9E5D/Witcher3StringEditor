using System.Globalization;
using Witcher3StringEditor.Contracts.Glossaries;

namespace Witcher3StringEditor.Services;

/// <summary>
///     A service that reads and manages local glossary files.
/// </summary>
/// <param name="provider"></param>
/// <param name="glossaryManager"></param>
internal class GlossaryService(
    IGlossaryProvider provider,
    IGlossaryManager glossaryManager)
    : IGlossaryService
{
    public Task<GlossaryInfo> GetGlossaryInfo(string filePath)
    {
        return provider.GetGlossaryInfo(filePath);
    }

    public Task<Dictionary<string, string>> GetEntries(GlossaryInfo glossary)
    {
        return provider.GetEntries(glossary);
    }

    public Task<GlossaryInfo?> Import(string filePath)
    {
        return glossaryManager.Import(filePath);
    }

    public void Remove(GlossaryInfo glossary)
    {
        glossaryManager.Remove(glossary);
    }

    public bool ContainsDuplicate(string filePath)
    {
        return glossaryManager.ContainsDuplicate(filePath);
    }

    public IEnumerable<GlossaryInfo> Find(CultureInfo? language)
    {
        return glossaryManager.Find(language);
    }
}