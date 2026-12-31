using CommunityToolkit.Mvvm.ComponentModel;
using GTranslate;
using GTranslate.Translators;
using HanumanInstitute.MvvmDialogs;
using Serilog;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Dialogs.ViewModels.States;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     Base class for translation view models
///     Provides common functionality for both single item and batch translation operations
///     Implements ObservableObject for property change notifications and IAsyncDisposable for async cleanup
/// </summary>
public abstract partial class TranslationViewModelBase : ObservableObject, IAsyncDisposable
{
    /// <summary>
    ///     The dialog service used to inform or question the user
    /// </summary>
    private protected readonly IDialogService DialogService;

    /// <summary>
    ///     The translation service used for translating text
    /// </summary>
    private protected readonly ITranslator Translator;

    /// <summary>
    ///     The collection of items to translate
    /// </summary>
    private protected readonly IReadOnlyList<ITrackableW3StringItem> W3StringItems;

    /// <summary>
    ///     The translation activity state machine shared by single-item and batch translation
    /// </summary>
    private readonly TranslationActivityStateMachine activityStateMachine = new();

    /// <summary>
    ///     The cancellation token source for managing translation operation cancellation
    /// </summary>
    private protected CancellationTokenSource? CancellationTokenSource;

    /// <summary>
    ///     Initializes a new instance of the TranslationViewModelBase class
    /// </summary>
    /// <param name="appSettings">Application settings service</param>
    /// <param name="translator">Translation service</param>
    /// <param name="w3StringItems">Collection of items to translate</param>
    /// <param name="dialogService">Dialog service used to inform or question the user</param>
    protected TranslationViewModelBase(IAppSettings appSettings, ITranslator translator,
        IReadOnlyList<ITrackableW3StringItem> w3StringItems, IDialogService dialogService)
    {
        Translator = translator; // Initialize the translator
        DialogService = dialogService; // Initialize the dialog service
        W3StringItems = w3StringItems; // Initialize the collection of items to translate
        Languages = GetSupportedLanguages(
            translator); // Get the supported languages for the translator and set the Languages property
        FormLanguage = Language.GetLanguage("en"); // Set the default source language to English
        ToLanguage =
            GetPreferredLanguage(
                appSettings); // Get the preferred target language from application settings and set the ToLanguage property
        activityStateMachine.StateChanged += OnActivityStateChanged; // Forward state changes to the derived view models
    }

    /// <summary>
    ///     Gets or sets the source language for translation
    /// </summary>
    [ObservableProperty]
    public partial ILanguage FormLanguage { get; set; }

    /// <summary>
    ///     Gets or sets the collection of supported languages for the current translator
    /// </summary>
    [ObservableProperty]
    public partial IEnumerable<ILanguage> Languages { get; private set; }

    /// <summary>
    ///     Gets or sets the target language for translation
    /// </summary>
    [ObservableProperty]
    public partial ILanguage ToLanguage { get; set; }

    /// <summary>
    ///     Gets a value indicating whether a translation operation is currently in progress
    /// </summary>
    public bool IsBusy => activityStateMachine.Current.IsBusy();

    /// <summary>
    ///     Disposes the view model asynchronously, cancelling and releasing any still running translation
    /// </summary>
    /// <returns>A ValueTask representing the asynchronous dispose operation</returns>
    public virtual async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this); // No finalizer is needed for this type
        if (CancellationTokenSource is not null)
        {
            // Cancel a still running translation before releasing the token source
            if (!CancellationTokenSource.IsCancellationRequested)
                await CancellationTokenSource.CancelAsync();
            CancellationTokenSource.Dispose();
        }
    }

    /// <summary>
    ///     Starts a translation unless one is already running
    /// </summary>
    protected void BeginTranslation()
    {
        activityStateMachine.Begin(); // Delegate the transition to the activity state machine
    }

    /// <summary>
    ///     Completes a running translation
    /// </summary>
    /// <param name="hasFailures">True when at least one item failed</param>
    protected void CompleteTranslation(bool hasFailures)
    {
        activityStateMachine.Complete(hasFailures); // Delegates the transition, including the failure outcome
    }

    /// <summary>
    ///     Moves a running translation into the cancelling state
    /// </summary>
    protected void RequestTranslationCancellation()
    {
        activityStateMachine.RequestCancel(); // Delegate the transition to the activity state machine
    }

    /// <summary>
    ///     Marks a running translation as canceled
    /// </summary>
    protected void CancelTranslation()
    {
        activityStateMachine.Cancel(); // Delegate the transition to the activity state machine
    }

    /// <summary>
    ///     Marks a running translation as failed
    /// </summary>
    protected void FailTranslation()
    {
        activityStateMachine.Fail(); // Delegate the transition to the activity state machine
    }

    /// <summary>
    ///     Returns the activity to idle, for example after navigating to another item
    /// </summary>
    protected void ResetTranslationActivity()
    {
        activityStateMachine.Reset(); // Delegate the transition to the activity state machine
    }

    /// <summary>
    ///     Waits for the specified operation to complete or for cancellation to be requested, whichever occurs first
    /// </summary>
    /// <typeparam name="TResult">The result type of the operation</typeparam>
    /// <param name="operation">The operation to wait for</param>
    /// <param name="cancellationToken">The token used to request cancellation</param>
    /// <returns>True if the operation completed before cancellation was requested, otherwise false</returns>
    private protected static async Task<bool> WaitWithCancellationAsync<TResult>(
        Task<TResult> operation, CancellationToken cancellationToken)
    {
        // Whichever task finishes first wins: the operation itself or the infinitely delayed cancellation task
        var completedTask = await Task.WhenAny(operation, Task.Delay(Timeout.Infinite, cancellationToken));
        return completedTask == operation; // True only when the operation finished before cancellation
    }

    /// <summary>
    ///     Called after the translation activity state changed
    /// </summary>
    /// <param name="previous">The previous activity state</param>
    /// <param name="current">The current activity state</param>
    private protected virtual void OnTranslationStateChanged(TranslationActivityState previous,
        TranslationActivityState current)
    {
        // Nothing to do in the base class; derived view models override this to react to state changes
    }

    /// <summary>
    ///     Forwards a state machine transition to the derived view model
    /// </summary>
    private void OnActivityStateChanged(TranslationActivityState previous, TranslationActivityState current)
    {
        // Only notify when the busy flag actually flipped
        if (previous.IsBusy() != current.IsBusy())
            OnPropertyChanged(nameof(IsBusy)); // Keep the IsBusy binding in the translation template in sync
        OnTranslationStateChanged(previous, current); // Let the derived view model react to the transition
    }

    /// <summary>
    ///     Called when the FormLanguage property changes
    /// </summary>
    /// <param name="value">The new source language value</param>
    partial void OnFormLanguageChanged(ILanguage value)
    {
        // Record the new source language for diagnostics
        Log.Debug("The source language has been changed to: {Name}", value.Name);
    }

    /// <summary>
    ///     Called when the ToLanguage property changes
    /// </summary>
    /// <param name="value">The new target language value</param>
    partial void OnToLanguageChanged(ILanguage value)
    {
        // Record the new target language for diagnostics
        Log.Debug("The target language has been changed to: {Name}", value.Name);
    }

    /// <summary>
    ///     Gets the collection of supported languages for a specific translator
    /// </summary>
    /// <param name="translator">The translator to get supported languages for</param>
    /// <returns>A collection of supported languages</returns>
    /// <remarks>
    ///     The translator answers for itself which languages it takes, which keeps this list from having to
    ///     name the services beside it: a translator that is registered and answers for itself cannot fall
    ///     out of step with it, and no language it does not take is offered
    /// </remarks>
    private static IEnumerable<ILanguage> GetSupportedLanguages(ITranslator translator)
    {
        // The translator decides which languages it accepts, so only those are offered in the UI
        return Language.LanguageDictionary.Values.Where(translator.IsLanguageSupported);
    }

    /// <summary>
    ///     Gets the preferred language from application settings
    /// </summary>
    /// <param name="appSettings">Application settings service</param>
    /// <returns>The preferred language</returns>
    private static Language GetPreferredLanguage(IAppSettings appSettings)
    {
        var cultureCode = appSettings.PreferredW3Language.CultureCode; // Get culture code for preferred language
        return cultureCode == "es-MX" ? new Language("es") : new Language(cultureCode); // Return preferred language
    }
}