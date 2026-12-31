namespace Witcher3StringEditor.ViewModels.States;

/// <summary>
///     Tracks the document session state and raises <see cref="StateChanged" /> only when the state
///     actually changed.
/// </summary>
internal sealed class DocumentStateMachine
{
    private DocumentState stateBeforeLoad; // The state to restore when a load fails

    /// <summary>
    ///     Gets the current document session state.
    /// </summary>
    public DocumentState Current { get; private set; } = new(DocumentPhase.Unloaded, false, false, 0, 0);

    /// <summary>
    ///     Occurs after the state changed.
    /// </summary>
    public event EventHandler? StateChanged;

    /// <summary>
    ///     Enters the loading phase, remembering the state to restore when the load fails.
    /// </summary>
    public void BeginLoad()
    {
        if (Current.Phase == DocumentPhase.Loading) return; // Do not record the loading state twice
        stateBeforeLoad = Current; // Remember the state to restore when the load fails
        // Enter the loading phase and drop any filter left over from the previous document
        Set(Current with { Phase = DocumentPhase.Loading, IsFiltering = false });
    }

    /// <summary>
    ///     Completes a load with the number of items the file yielded.
    /// </summary>
    /// <param name="itemCount">The number of items the loaded file holds</param>
    /// <param name="hasUnsavedChanges">Whether the loaded items already carry unsaved changes</param>
    public void LoadSucceeded(int itemCount, bool hasUnsavedChanges)
    {
        // A file without items leaves the document in the empty phase; every item starts visible
        Set(Current with
        {
            Phase = itemCount > 0 ? DocumentPhase.Loaded : DocumentPhase.Empty, // Choose the phase from the item count
            ItemCount = itemCount, // Publish the number of items the file holds
            VisibleItemCount = itemCount, // Nothing is filtered out yet
            IsFiltering = false, // A new document starts without a filter
            HasUnsavedChanges = hasUnsavedChanges // Keep the change state reported by the loader
        });
    }

    /// <summary>
    ///     Restores the state recorded before <see cref="BeginLoad" />.
    /// </summary>
    public void LoadFailed()
    {
        Set(stateBeforeLoad); // Roll back to the state that was active before the load began
    }

    /// <summary>
    ///     Synchronizes the phase with the number of items in the open document.
    /// </summary>
    /// <param name="itemCount">The current number of items</param>
    public void UpdateItemCount(int itemCount)
    {
        // Only a document that is already open has a phase and a count to update
        if (Current.Phase is not (DocumentPhase.Loaded or DocumentPhase.Empty)) return;
        Set(Current with
        {
            Phase = itemCount > 0
                ? DocumentPhase.Loaded
                : DocumentPhase.Empty, // Removing the last item empties the document
            ItemCount = itemCount, // Publish the new number of items
            VisibleItemCount =
            Math.Min(Current.VisibleItemCount, itemCount) // Never report more visible rows than items exist
        });
    }

    /// <summary>
    ///     Records whether the open document holds unsaved changes.
    /// </summary>
    /// <param name="hasUnsavedChanges">True when at least one item was modified</param>
    public void SetUnsavedChanges(bool hasUnsavedChanges)
    {
        // Changes only matter while a document is open
        if (Current.Phase is not (DocumentPhase.Loaded or DocumentPhase.Empty)) return;
        Set(Current with { HasUnsavedChanges = hasUnsavedChanges }); // Publish the new unsaved-changes flag
    }

    /// <summary>
    ///     Records whether a search filter is active and how many rows it leaves visible.
    /// </summary>
    /// <param name="isFiltering">True when the search box holds a query</param>
    /// <param name="visibleItemCount">The number of rows the current filter leaves visible</param>
    public void SetFilter(bool isFiltering, int visibleItemCount)
    {
        // A filter only applies to an open document
        if (Current.Phase is not (DocumentPhase.Loaded or DocumentPhase.Empty)) return;
        Set(Current with
        {
            IsFiltering = isFiltering, VisibleItemCount = visibleItemCount
        }); // Publish the filter state and visible rows
    }

    /// <summary>
    ///     Applies the next state and raises <see cref="StateChanged" /> only when it differs from <see cref="Current" />.
    /// </summary>
    /// <param name="next">The state to apply</param>
    private void Set(DocumentState next)
    {
        if (next == Current) return; // Nothing changed, so no notification is needed
        Current = next; // Store the new state
        StateChanged?.Invoke(this, EventArgs.Empty); // Notify listeners about the state change
    }
}