using System.Globalization;
using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using GTranslate;
using GTranslate.Translators;
using HanumanInstitute.MvvmDialogs;
using Serilog;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Dialogs.ViewModels.States;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Shared.Extensions;
using Witcher3StringEditor.Shared.Messaging;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     ViewModel for single item translation operations
///     Handles translation of individual items with navigation between items
///     Inherits from TranslationViewModelBase to share common translation functionality
/// </summary>
public sealed partial class SingleItemTranslationViewModel : TranslationViewModelBase
{
    /// <summary>
    ///     Initializes a new instance of the SingleItemTranslationViewModel class
    /// </summary>
    /// <param name="appSettings">Application settings service</param>
    /// <param name="translator">Translation service</param>
    /// <param name="w3StringItems">Collection of items to translate</param>
    /// <param name="index">Initial index of the item to translate</param>
    /// <param name="dialogService">Dialog service used to inform or question the user</param>
    public SingleItemTranslationViewModel(IAppSettings appSettings, ITranslator translator,
        IReadOnlyList<ITrackableW3StringItem> w3StringItems,
        int index, IDialogService dialogService)
        : base(appSettings, translator, w3StringItems, dialogService)
    {
        CurrentItemIndex = index;
        // The initial index may equal the property's default, in which case setting it raises no
        // change and the model has to be built here instead of by the change handler below.
        CurrentTranslateItemModel ??= CreateTranslateItemModel(CurrentItemIndex);
    }

    /// <summary>
    ///     Gets or sets the index of the currently selected item for translation
    ///     Notifies CanExecute changes for Previous and Next commands when this value changes
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand))]
    public partial int CurrentItemIndex { get; private set; }

    /// <summary>
    ///     Gets or sets the current translate item model containing the text to translate
    /// </summary>
    [ObservableProperty]
    public partial TranslateItemModel? CurrentTranslateItemModel { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the Save command can be executed
    ///     Save is available when no translation operation is in progress
    /// </summary>
    private bool CanSave => !IsBusy;

    /// <summary>
    ///     Gets a value indicating whether the Previous command can be executed
    ///     Previous is available when not at the first item and no translation operation is in progress
    /// </summary>
    private bool CanPrevious => CurrentItemIndex > 0 && !IsBusy;

    /// <summary>
    ///     Gets a value indicating whether the Next command can be executed
    ///     Next is available when not at the last item and no translation operation is in progress
    /// </summary>
    private bool CanNext => CurrentItemIndex < W3StringItems.Count - 1 && !IsBusy;

    /// <summary>
    ///     Called when the translation activity state changes
    ///     Refreshes the commands that depend on the busy state and notifies other components
    /// </summary>
    private protected override void OnTranslationStateChanged(TranslationActivityState previous,
        TranslationActivityState current)
    {
        PreviousCommand.NotifyCanExecuteChanged(); // Refresh command states
        NextCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        if (previous.IsBusy() == current.IsBusy()) return; // Notify only when the busy boundary changes
        _ = WeakReferenceMessenger.Default.Send(new ValueChangedMessage<bool>(current.IsBusy()),
            MessageTokens.TranslatorIsBusy); // Notify other components of the busy state change
    }

    /// <summary>
    ///     Called when the CurrentItemIndex property changes
    ///     Updates the current translate item model with the selected item's data
    /// </summary>
    /// <param name="value">The new current item index value</param>
    partial void OnCurrentItemIndexChanged(int value)
    {
        CurrentTranslateItemModel = CreateTranslateItemModel(value);
        ResetTranslationActivity(); // A new item starts from the idle activity state
    }

    /// <summary>
    ///     Builds the translation item model of the item at the given index
    /// </summary>
    /// <param name="index">The index of the item in the collection</param>
    /// <returns>The model holding the item's original text</returns>
    private TranslateItemModel CreateTranslateItemModel(int index)
    {
        // Take the selected item and create a model that carries its tracking id and original text
        var selectedItem = W3StringItems[index];
        return new TranslateItemModel { Id = selectedItem.TrackingId, Text = selectedItem.Text };
    }

    /// <summary>
    ///     Translates the current item's text
    ///     Uses the configured translator to perform the translation operation
    /// </summary>
    [RelayCommand]
    private async Task Translate()
    {
        if (IsBusy) return; // Ignore a second request while a translation is already running
        try
        {
            if (string.IsNullOrWhiteSpace(CurrentTranslateItemModel
                    ?.TranslatedText)) // Check if translation text is empty
            {
                BeginTranslation(); // Enter the translating activity state
                CurrentTranslateItemModel?.BeginTranslation(); // Enter the item's translating state
                Guard.IsNotNullOrWhiteSpace(CurrentTranslateItemModel?.Text);
                CancellationTokenSource?.Dispose(); // Dispose of the cancellation token source
                CancellationTokenSource = new CancellationTokenSource(); // Create a new cancellation token source
                CurrentTranslateItemModel.TranslatedText = string.Empty; // Clear the translation text
                Log.Debug("Starting translation of item {ItemId}", CurrentTranslateItemModel.Id);
                var (success, translation) = await ExecuteTranslationTask(CurrentTranslateItemModel.Text,
                    ToLanguage, FormLanguage, CancellationTokenSource);
                if (success) // Check if translation was successful
                {
                    Guard.IsNotNullOrWhiteSpace(translation); // Check if translation result is not empty
                    CurrentTranslateItemModel.TranslatedText = translation; // Set the translation text
                    CurrentTranslateItemModel.MarkTranslated(); // Mark the item as translated
                    CompleteTranslation(false); // Complete the activity
                    Log.Debug("Translation completed for item {ItemId}", CurrentTranslateItemModel.Id);
                }
                else
                {
                    CurrentTranslateItemModel.MarkCancelled(); // Mark the item as canceled
                    CancelTranslation(); // Complete the activity as canceled
                }
            }
            else
            {
                // Tell the user that the item has already been translated
                await DialogService.MessageBoxNotifyAsync(this, Strings.TranslationNotEmptyMessage,
                    Strings.TranslationNotEmptyCaption, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            CurrentTranslateItemModel?.MarkFailed(); // Mark the item as failed
            FailTranslation(); // Complete the activity as failed
            const string errorMessage = "The translator: {0} returned an error. Exception: {1}";
            await DialogService.MessageBoxNotifyAsync(this,
                string.Format(CultureInfo.InvariantCulture, errorMessage, Translator.Name, ex.Message),
                Strings.TranslateErrorCaption, MessageBoxIcon.Warning);
            Log.Error(ex,
                "The translator {TranslatorName} returned an error while translating item {ItemId}",
                Translator.Name, CurrentTranslateItemModel?.Id); // Log error with the failing item context
        }
    }

    /// <summary>
    ///     Runs the translator for the given text and waits until it finishes or cancellation is requested.
    /// </summary>
    /// <param name="text">The text to translate</param>
    /// <param name="toLanguage">The target language</param>
    /// <param name="formLanguage">The source language</param>
    /// <param name="cancellationTokenSource">The cancellation token source</param>
    /// <returns>A Result containing the translated text if successful</returns>
    private async Task<(bool, string)> ExecuteTranslationTask(string text,
        ILanguage toLanguage, ILanguage formLanguage, CancellationTokenSource cancellationTokenSource)
    {
        var translateTask = Translator.TranslateAsync(text, toLanguage, formLanguage); // Start translation
        return await WaitWithCancellationAsync( // Wait for completion or cancellation
            translateTask, cancellationTokenSource.Token)
            ? (true, (await translateTask).Translation)
            : (false, string.Empty); // Return result or failure
    }

    /// <summary>
    ///     Saves the translated text to the underlying data model
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task Save()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(CurrentTranslateItemModel
                    ?.TranslatedText)) // Check if translation text is not empty
                SaveTranslation(); // Save translation
            else
                await DialogService.MessageBoxNotifyAsync(this, Strings.TranslatedTextInvalidMessage,
                    Strings.TranslatedTextInvalidCaption,
                    MessageBoxIcon.Warning); // Tell the user that there is nothing to save
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to save translation"); // Log error
        }
    }

    /// <summary>
    ///     Navigates to another item (previous or next) in the collection
    ///     Automatically saves the current translation if it hasn't been saved yet
    /// </summary>
    /// <param name="direction">The direction to navigate (-1 for previous, 1 for next)</param>
    private async Task Navigate(int direction)
    {
        try
        {
            if (CurrentTranslateItemModel is { HasUnsavedTranslation: true } // Check if current translation is unsaved
                && await DialogService.MessageBoxConfirmAsync(this, // Ask user to confirm save
                    Strings.TranslatedTextNoSavedMessage,
                    Strings.TranslatedTextNoSavedCaption, MessageBoxIcon.Warning))
                SaveTranslation(); // Save the translation if confirmed
            CurrentItemIndex += direction; // Move to the next/previous item
            Log.Debug("Translator {TranslatorName} moved to {Direction} item (new index: {NewIndex})",
                Translator.Name, direction > 0 ? "next" : "previous", CurrentItemIndex); // Log navigation
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to move to {Direction} item",
                direction > 0 ? "next" : "previous"); // Log error
        }
    }

    /// <summary>
    ///     Saves the current translation to the underlying data model
    ///     Finds the original item by ID, clones it, updates the text, and sends a message with the updated item
    /// </summary>
    private void SaveTranslation()
    {
        Guard.IsNotNull(CurrentTranslateItemModel); // Ensure we have a current item
        var found = W3StringItems // Find the original item by ID
            .First(x => x.TrackingId == CurrentTranslateItemModel?.Id);
        found.Text = CurrentTranslateItemModel.TranslatedText; // Update with translated text
        CurrentTranslateItemModel.MarkSaved(); // Mark as saved
    }

    /// <summary>
    ///     Navigates to the previous item in the collection
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanPrevious))]
    private async Task Previous()
    {
        await Navigate(-1); // Move one item back (saves unsaved translation first)
    }

    /// <summary>
    ///     Navigates to the next item in the collection
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanNext))]
    private async Task Next()
    {
        await Navigate(1); // Move one item forward (saves unsaved translation first)
    }
}