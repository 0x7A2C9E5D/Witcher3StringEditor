namespace Witcher3StringEditor.Dialogs.ViewModels.States;

/// <summary>
///     Tracks the translation state of a single item and reports every actual transition.
/// </summary>
internal sealed class TranslationItemStateMachine
{
    /// <summary>
    ///     Gets the current item state.
    /// </summary>
    public TranslationItemState Current { get; private set; } = TranslationItemState.Empty;

    /// <summary>
    ///     Occurs after the state changed.
    /// </summary>
    public event Action? StateChanged;

    /// <summary>
    ///     Moves an untranslated, failed or canceled item into the translating state.
    /// </summary>
    public void BeginTranslation()
    {
        // Only an untranslated, failed or canceled item can start a new translation
        if (Current is TranslationItemState.Empty or TranslationItemState.Failed
            or TranslationItemState.Cancelled)
            Set(TranslationItemState.Translating);
    }

    /// <summary>
    ///     Marks a translating item as translated.
    /// </summary>
    public void MarkTranslated()
    {
        // Only a translating item can become translated
        TransitionFrom(TranslationItemState.Translating, TranslationItemState.Translated);
    }

    /// <summary>
    ///     Marks a translating item as failed.
    /// </summary>
    public void MarkFailed()
    {
        // Only a translating item can fail
        TransitionFrom(TranslationItemState.Translating, TranslationItemState.Failed);
    }

    /// <summary>
    ///     Marks a translating item as canceled.
    /// </summary>
    public void MarkCancelled()
    {
        // Only a translating item can be canceled
        TransitionFrom(TranslationItemState.Translating, TranslationItemState.Cancelled);
    }

    /// <summary>
    ///     Marks a translated item as saved.
    /// </summary>
    public void MarkSaved()
    {
        // Only translated text that has not been written back yet can be saved
        TransitionFrom(TranslationItemState.Translated, TranslationItemState.Saved);
    }

    /// <summary>
    ///     Applies a manual text edit: text makes the item translated again, an empty value clears it.
    /// </summary>
    /// <param name="hasText">Whether the translated text is not empty</param>
    public void TextChanged(bool hasText)
    {
        // Manual edits are ignored while the item is being translated
        if (Current == TranslationItemState.Translating) return;
        Set(hasText ? TranslationItemState.Translated : TranslationItemState.Empty);
    }

    /// <summary>
    ///     Moves to the next state only when the current state matches the expected one.
    /// </summary>
    /// <param name="expected">The state the item must currently be in</param>
    /// <param name="next">The state to move to</param>
    private void TransitionFrom(TranslationItemState expected, TranslationItemState next)
    {
        // Reject transitions that do not start from the expected state
        if (Current != expected) return;
        Set(next);
    }

    /// <summary>
    ///     Moves to the next state and raises <see cref="StateChanged" /> when the state actually changes.
    /// </summary>
    /// <param name="next">The state to move to</param>
    private void Set(TranslationItemState next)
    {
        // Nothing to do (and no notification) when the state stays the same
        if (next == Current) return;
        Current = next;
        StateChanged?.Invoke(); // Notify listeners that the item state changed
    }
}