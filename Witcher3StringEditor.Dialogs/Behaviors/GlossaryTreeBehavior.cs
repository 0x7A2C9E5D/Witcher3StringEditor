using System.Windows;
using System.Windows.Controls;
using Microsoft.Xaml.Behaviors;
using Witcher3StringEditor.Glossaries;

namespace Witcher3StringEditor.Dialogs.Behaviors;

/// <summary>
///     A behavior class for handling selection changes in a TreeView
/// </summary>
internal class GlossaryTreeBehavior : Behavior<TreeView>
{
    /// <summary>
    ///     Dependency property for storing the selected item
    /// </summary>
    public static readonly DependencyProperty SelectedItemProperty =
        DependencyProperty.Register(nameof(SelectedItem), typeof(object), typeof(GlossaryTreeBehavior),
            new PropertyMetadata(null));

    /// <summary>
    ///     Gets or sets the selected item
    /// </summary>
    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    /// <summary>
    ///     Called when the behavior is attached to the AssociatedObject
    ///     Registers necessary event handlers
    /// </summary>
    protected override void OnAttached()
    {
        AssociatedObject.SelectedItemChanged +=
            AssociatedObject_SelectedItemChanged; // Track selection changes of the tree view
    }

    /// <summary>
    ///     Called when the behavior is detached from the AssociatedObject
    ///     Unregisters event handlers
    /// </summary>
    protected override void OnDetaching()
    {
        AssociatedObject.SelectedItemChanged -= AssociatedObject_SelectedItemChanged; // Stop tracking selection changes
    }

    /// <summary>
    ///     Handles the SelectedItemChanged event of the TreeView
    ///     Updates the SelectedItem property if the selected value is of type GlossaryInfo
    /// </summary>
    private void AssociatedObject_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        // Only a selected glossary item counts as a selection; group nodes clear it
        SelectedItem = e.NewValue is GlossaryInfo ? e.NewValue : null;
    }
}