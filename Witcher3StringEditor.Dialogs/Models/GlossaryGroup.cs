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
    ///     Gets the target language of the glossary group
    /// </summary>
    public CultureInfo TargetLanguage { get; } = targetLanguage;

    /// <summary>
    ///     Gets the glossaries that belong to the group
    /// </summary>
    public ObservableCollection<GlossaryInfo> Glossaries { get; } = glossaries.ToObservableCollection();
}