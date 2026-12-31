using System.Windows;
using iNKORE.UI.WPF.Modern.Controls;
using Microsoft.Xaml.Behaviors;
using Syncfusion.UI.Xaml.Grid;

namespace Witcher3StringEditor.Shared.Behaviors;

/// <summary>
///     An attached behavior for SfDataGrid that configures its search helper and wires
///     an AutoSuggestBox to perform and clear searches. Shared by the backup, log,
///     recent files and glossary manager dialogs.
/// </summary>
public class SfDataGridSearchBehavior : Behavior<SfDataGrid>
{
    /// <summary>
    ///     Dependency property for the search box whose query is applied to the grid.
    /// </summary>
    public static readonly DependencyProperty SearchBoxProperty = DependencyProperty.Register(
        nameof(SearchBox), typeof(AutoSuggestBox), typeof(SfDataGridSearchBehavior),
        new PropertyMetadata(null, OnSearchBoxChanged));

    /// <summary>
    ///     The search box currently subscribed to, tracked so old subscriptions can be removed.
    /// </summary>
    private AutoSuggestBox? attachedSearchBox;

    /// <summary>
    ///     Gets or sets the AutoSuggestBox that drives the grid search.
    /// </summary>
    public AutoSuggestBox? SearchBox
    {
        get => (AutoSuggestBox?)GetValue(SearchBoxProperty);
        set => SetValue(SearchBoxProperty, value);
    }

    /// <summary>
    ///     Called when the behavior is attached to the AssociatedObject.
    ///     Configures the search helper and subscribes to the search box events.
    /// </summary>
    protected override void OnAttached()
    {
        // Configure the grid search helper for case-insensitive filtering without highlights.
        AssociatedObject.SearchHelper.AllowFiltering = true;
        AssociatedObject.SearchHelper.AllowCaseSensitiveSearch = false;
        AssociatedObject.SearchHelper.CanHighlightSearchText = false;
        // Wire the configured search box, if one was set before attachment.
        AttachSearchBox(SearchBox);
    }

    /// <summary>
    ///     Called when the behavior is detached from the AssociatedObject.
    ///     Unsubscribes from the search box events.
    /// </summary>
    protected override void OnDetaching()
    {
        // Passing null unsubscribes from the current search box.
        AttachSearchBox(null);
    }

    /// <summary>
    ///     Handles changes of the SearchBox dependency property.
    /// </summary>
    private static void OnSearchBoxChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // Rewire the behavior to the newly assigned search box.
        ((SfDataGridSearchBehavior)d).AttachSearchBox((AutoSuggestBox?)e.NewValue);
    }

    /// <summary>
    ///     Swaps the event subscription to the given search box, if any.
    /// </summary>
    /// <param name="searchBox">The search box to subscribe to, or null to unsubscribe.</param>
    private void AttachSearchBox(AutoSuggestBox? searchBox)
    {
        // Ignore no-op changes so existing subscriptions stay intact.
        if (ReferenceEquals(attachedSearchBox, searchBox)) return;
        // Detach from the previous search box before switching.
        if (attachedSearchBox is not null)
        {
            attachedSearchBox.QuerySubmitted -= SearchBox_OnQuerySubmitted;
            attachedSearchBox.TextChanged -= SearchBox_OnTextChanged;
        }

        attachedSearchBox = searchBox;
        // Nothing to attach when the search box was cleared.
        if (searchBox is null) return;
        // Subscribe to the new search box events.
        searchBox.QuerySubmitted += SearchBox_OnQuerySubmitted;
        searchBox.TextChanged += SearchBox_OnTextChanged;
    }

    /// <summary>
    ///     Performs a search in the data grid when a non-empty query is submitted.
    /// </summary>
    private void SearchBox_OnQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        // Ignore blank queries and search the grid with the submitted text.
        if (string.IsNullOrWhiteSpace(args.QueryText)) return;
        AssociatedObject.SearchHelper.Search(args.QueryText);
    }

    /// <summary>
    ///     Clears the grid search when the search box text becomes empty.
    /// </summary>
    private void SearchBox_OnTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        // Clearing the search box resets any active grid filter.
        if (string.IsNullOrEmpty(sender.Text))
            AssociatedObject.SearchHelper.ClearSearch();
    }
}