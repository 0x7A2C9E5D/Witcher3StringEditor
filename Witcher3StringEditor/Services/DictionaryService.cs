using System.Globalization;
using Witcher3StringEditor.Contracts.Dictionaries;

namespace Witcher3StringEditor.Services;

/// <summary>
///     A service that reads and manages local dictionary files.
/// </summary>
/// <param name="provider"></param>
/// <param name="dictionaryManager"></param>
internal class DictionaryService(
    IDictionaryProvider provider,
    IDictionaryManager dictionaryManager)
    : IDictionaryService
{
    public Task<DictionaryInfo> GetDictionaryInfo(string filePath)
    {
        return provider.GetDictionaryInfo(filePath);
    }

    public Task<Dictionary<string, string>> GetEntries(DictionaryInfo dictionary)
    {
        return provider.GetEntries(dictionary);
    }

    public Task<DictionaryInfo?> Import(string filePath)
    {
        return dictionaryManager.Import(filePath);
    }

    public void Remove(DictionaryInfo dictionary)
    {
        dictionaryManager.Remove(dictionary);
    }

    public bool ContainsDuplicate(string filePath)
    {
        return dictionaryManager.ContainsDuplicate(filePath);
    }

    public IEnumerable<DictionaryInfo> Find(CultureInfo? language)
    {
        return dictionaryManager.Find(language);
    }
}