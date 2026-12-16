using System.Collections.ObjectModel;
using System.Globalization;
using Syncfusion.Data.Extensions;
using Witcher3StringEditor.Contracts.Glossaries;

namespace Witcher3StringEditor.Dialogs.Models;

/// <summary>
///     A class representing a group of glossaries
/// </summary>
public class GlossaryGroup(CultureInfo targetLanguage, List<GlossaryInfo> glossaries)
{
    /// <summary>
    ///     Initializes a new instance of the GlossaryGroup class
    /// </summary>
    public CultureInfo TargetLanguage { get; } = targetLanguage;

    /// <summary>
    ///     Initializes a new instance of the GlossaryGroup class
    /// </summary>
    public ObservableCollection<GlossaryInfo> Glossaries { get; } = glossaries.ToObservableCollection();
}