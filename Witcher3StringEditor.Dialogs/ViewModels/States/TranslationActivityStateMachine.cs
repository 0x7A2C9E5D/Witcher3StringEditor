namespace Witcher3StringEditor.Dialogs.ViewModels.States;

/// <summary>
///     Tracks the translation activity state and reports every actual transition.
/// </summary>
internal sealed class TranslationActivityStateMachine
{
    /// <summary>
    ///     Gets the current activity state.
    /// </summary>
    public TranslationActivityState Current { get; private set; } = TranslationActivityState.Idle;

    /// <summary>
    ///     Occurs after the state changed; the arguments are the previous and the current state.
    /// </summary>
    public event Action<TranslationActivityState, TranslationActivityState>? StateChanged;

    /// <summary>
    ///     Starts a translation unless one is already running.
    /// </summary>
    public void Begin()
    {
        // Ignore the request when a translation is already running
        if (Current.IsBusy()) return;
        Set(TranslationActivityState.Translating);
    }

    /// <summary>
    ///     Moves a running translation into the cancelling state.
    /// </summary>
    public void RequestCancel()
    {
        // Cancelling is only possible while a translation is actively running
        if (Current != TranslationActivityState.Translating) return;
        Set(TranslationActivityState.Cancelling);
    }

    /// <summary>
    ///     Completes a running translation.
    /// </summary>
    /// <param name="hasFailures">True when at least one item failed</param>
    public void Complete(bool hasFailures)
    {
        // A translation can only complete while it is still busy (translating or cancelling)
        if (!Current.IsBusy()) return;
        Set(hasFailures
            ? TranslationActivityState.CompletedWithFailures
            : TranslationActivityState.Completed);
    }

    /// <summary>
    ///     Marks a running translation as canceled.
    /// </summary>
    public void Cancel()
    {
        // Only a running translation can be marked as canceled
        if (!Current.IsBusy()) return;
        Set(TranslationActivityState.Cancelled);
    }

    /// <summary>
    ///     Marks a running translation as failed.
    /// </summary>
    public void Fail()
    {
        // Only a running translation can be marked as failed
        if (!Current.IsBusy()) return;
        Set(TranslationActivityState.Failed);
    }

    /// <summary>
    ///     Returns to the idle state, for example after navigating to another item.
    /// </summary>
    public void Reset()
    {
        // Unconditionally return to idle; Set ignores the call when already idle
        Set(TranslationActivityState.Idle);
    }

    /// <summary>
    ///     Moves to the next state and raises <see cref="StateChanged" /> when the state actually changes.
    /// </summary>
    /// <param name="next">The state to move to</param>
    private void Set(TranslationActivityState next)
    {
        // Nothing to do (and no notification) when the state stays the same
        if (next == Current) return;
        var previous = Current;
        Current = next;
        StateChanged?.Invoke(previous, next); // Report the previous and the new state
    }
}