using System.Collections.ObjectModel;
using System.Globalization;
using Syncfusion.Data.Extensions;
using Witcher3StringEditor.Contracts.Dictionaries;

namespace Witcher3StringEditor.Dialogs.Models;

/// <summary>
///     A class representing a group of dictionaries
/// </summary>
public class DictionaryGroup(CultureInfo targetLanguage, List<DictionaryInfo> dictionaries)
{
    /// <summary>
    ///     Initializes a new instance of the DictionaryGroup class
    /// </summary>
    public CultureInfo TargetLanguage { get; } = targetLanguage;

    /// <summary>
    ///     Initializes a new instance of the DictionaryGroup class
    /// </summary>
    public ObservableCollection<DictionaryInfo> Dictionaries { get; } = dictionaries.ToObservableCollection();
}