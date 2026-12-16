using System.Windows;
using System.Windows.Controls;
using Witcher3StringEditor.Contracts.Glossaries;
using Witcher3StringEditor.Dialogs.Models;

namespace Witcher3StringEditor.Dialogs.TemplateSelectors;

/// <summary>
///     A DataTemplateSelector that selects the appropriate data template based on the type of glossary tree view model
/// </summary>
public class GlossaryTreeTemplateSelector : DataTemplateSelector
{
    /// <summary>
    ///     Gets or sets the data template for glossary group
    /// </summary>
    public DataTemplate? GlossaryGroupTemplate { get; set; }

    /// <summary>
    ///     Gets or sets the data template for glossary item
    /// </summary>
    public DataTemplate? GlossaryItemTemplate { get; set; }

    /// <summary>
    ///     Selects the appropriate data template based on the type of the item
    /// </summary>
    /// <param name="item"></param>
    /// <param name="container"></param>
    /// <returns>
    ///     The DataTemplate to use for the item, or null if no appropriate template is found
    /// </returns>
    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        return item switch
        {
            GlossaryGroup => GlossaryGroupTemplate,
            GlossaryInfo => GlossaryItemTemplate,
            _ => null
        };
    }
}