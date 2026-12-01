using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using GTranslate;
using GTranslate.Translators;
using HanumanInstitute.MvvmDialogs;
using Serilog;
using Syncfusion.Data.Extensions;
using Witcher3StringEditor.Contracts.Dictionaries;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Dialogs.ViewModels.States;
using Witcher3StringEditor.Locales;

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
    ///     The dictionary service used for managing dictionaries
    /// </summary>
    private protected readonly IDictionaryService? DictionaryService;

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
    /// <param name="dictionaryService">Dictionary service</param>
    protected TranslationViewModelBase(IAppSettings appSettings, ITranslator translator,
        IReadOnlyList<ITrackableW3StringItem> w3StringItems, IDialogService dialogService,
        IDictionaryService? dictionaryService = null)
    {
        Translator = translator; // Initialize the translator
        DialogService = dialogService; // Initialize the dialog service
        DictionaryService = dictionaryService; // Initialize the dictionary service (optional)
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
    ///     Gets or sets a value indicating whether the dictionary service is supported
    /// </summary>
    [ObservableProperty]
    public partial bool IsDictionarySupported { get; set; }

    /// <summary>
    ///     Gets or sets the collection of supported languages for the current translator
    /// </summary>
    [ObservableProperty]
    public partial IEnumerable<ILanguage> Languages { get; private set; }

    /// <summary>
    ///     Gets or sets the selected dictionary for translation
    /// </summary>
    [ObservableProperty]
    public partial DictionaryInfo? SelectedDictionary { get; set; }

    /// <summary>
    ///     Gets or sets the target language for translation
    /// </summary>
    [ObservableProperty]
    public partial ILanguage ToLanguage { get; set; }

    private protected DictionaryInfo NoneDictionary { get; } = new(
        string.Empty,
        Strings.NoDictionary,
        string.Empty,
        CultureInfo.GetCultureInfo("en"),
        CultureInfo.GetCultureInfo("en"),
        0);

    /// <summary>
    ///     Updates the availability of the dictionary service
    /// </summary>
    public ObservableCollection<DictionaryInfo> Dictionaries { get; } = [];

    /// <summary>
    ///     Gets a value indicating whether a translation operation is currently in progress
    /// </summary>
    public bool IsBusy => activityStateMachine.Current.IsBusy();


    /// <summary>
    ///     Gets a value indicating whether the translation operation is busy
    /// </summary>
    /// <returns>A ValueTask representing the asynchronous dispose operation</returns>
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (CancellationTokenSource is not null)
        {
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
        activityStateMachine.Begin();
    }

    /// <summary>
    ///     Completes a running translation
    /// </summary>
    /// <param name="hasFailures">True when at least one item failed</param>
    protected void CompleteTranslation(bool hasFailures)
    {
        activityStateMachine.Complete(hasFailures);
    }

    /// <summary>
    ///     Moves a running translation into the cancelling state
    /// </summary>
    protected void RequestTranslationCancellation()
    {
        activityStateMachine.RequestCancel();
    }

    /// <summary>
    ///     Marks a running translation as canceled
    /// </summary>
    protected void CancelTranslation()
    {
        activityStateMachine.Cancel();
    }

    /// <summary>
    ///     Marks a running translation as failed
    /// </summary>
    protected void FailTranslation()
    {
        activityStateMachine.Fail();
    }

    /// <summary>
    ///     Returns the activity to idle, for example after navigating to another item
    /// </summary>
    protected void ResetTranslationActivity()
    {
        activityStateMachine.Reset();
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
        var completedTask = await Task.WhenAny(operation, Task.Delay(Timeout.Infinite, cancellationToken));
        return completedTask == operation;
    }

    /// <summary>
    ///     Checks if the current language is supported by the dictionary service
    /// </summary>
    /// <returns>
    ///     <code>true</code> if the language is supported, <code>false</code> otherwise.
    /// </returns>
    private bool IsDictionaryAvailable()
    {
        // Dictionary is only supported for Microsoft Translator when the source language is English
        return Translator is MicrosoftTranslator && IsEnglishCulture(FormLanguage);
    }

    /// <summary>
    ///     Checks if a given language is English
    /// </summary>
    /// <param name="language"></param>
    /// <returns>
    ///     <code>true</code> if the language is English, <code>false</code> otherwise.
    /// </returns>
    private static bool IsEnglishCulture(ILanguage language)
    {
        var culture = CultureInfo.GetCultureInfo(language.ISO6391); // Get the culture info for the given language
        return IsEnglishCulture(culture); // Check if the culture is English using the helper method
    }

    /// <summary>
    ///     Checks if a given culture is English
    /// </summary>
    /// <param name="culture"></param>
    /// <returns>
    ///     <code>true</code> if the culture is English, <code>false</code> otherwise.
    /// </returns>
    private static bool IsEnglishCulture(CultureInfo culture)
    {
        var enCultureName = CultureInfo.GetCultureInfo("en").Name; // Get the culture name for English
        return culture.Name == enCultureName ||
               culture.Parent.Name ==
               enCultureName; // Check if the culture is English or has English as its parent culture
    }

    /// <summary>
    ///     Called after the translation activity state changed
    /// </summary>
    /// <param name="previous">The previous activity state</param>
    /// <param name="current">The current activity state</param>
    private protected virtual void OnTranslationStateChanged(TranslationActivityState previous,
        TranslationActivityState current)
    {
    }

    /// <summary>
    ///     Forwards a state machine transition to the derived view model
    /// </summary>
    private void OnActivityStateChanged(TranslationActivityState previous, TranslationActivityState current)
    {
        if (previous.IsBusy() != current.IsBusy())
            OnPropertyChanged(nameof(IsBusy)); // Keep the IsBusy binding in the translation template in sync
        OnTranslationStateChanged(previous, current);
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

    /// <summary>
    ///     Called when the FormLanguage property changes
    ///     Logs the change in source language
    /// </summary>
    /// <param name="value">The new source language value</param>
    partial void OnFormLanguageChanged(ILanguage value)
    {
        UpdateDictionaryAvailability(); // Update dictionary availability based on the new source language
        Log.Debug("The source language has been changed to: {Name}",
            value.Name); // Log the change in source language
    }

    /// <summary>
    ///     Updates the availability of the dictionary service
    /// </summary>
    private void UpdateDictionaryAvailability()
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (ToLanguage is null || DictionaryService is null) return; // If target language is null, exit early
        IsDictionarySupported = IsDictionaryAvailable(); // Update dictionary availability 
        if (!IsDictionarySupported) return; // If dictionary is not supported, exit early
        LoadDictionaries(); // Load dictionaries for the current language
    }

    /// <summary>
    ///     Loads dictionaries for the current target language.
    /// </summary>
    private void LoadDictionaries()
    {
        ResetDictionaries(); // Initialize the dictionary collection
        var targetLanguage =
            CultureInfo.GetCultureInfo(ToLanguage.ISO6391); // Get the culture info for the target language
        var matchingDictionaries =
            DictionaryService!.Find(targetLanguage).ToArray(); // Find matching dictionaries for the target language
        AddMatchingDictionaries(matchingDictionaries); // Add matching dictionaries to the collection

        Log.Information(
            "Dictionary availability has been updated. Is supported: {IsSupported}. Found {Count} matching dictionaries for target language: {W3Language}",
            IsDictionarySupported, matchingDictionaries.Length,
            ToLanguage.Name); // Log the updated dictionary availability
    }

    /// <summary>
    ///     Initializes the dictionary collection with default values.
    /// </summary>
    private void ResetDictionaries()
    {
        if (Dictionaries.Count >= 1)
            Dictionaries.Clear(); // Clear the dictionary collection if it already contains items
        Dictionaries.Add(NoneDictionary); // Add the "None" dictionary to the collection
        SelectedDictionary = NoneDictionary; // Set the selected dictionary to "None"
    }

    /// <summary>
    ///     Adds matching dictionaries to the collection.
    /// </summary>
    /// <param name="matchingDictionaries">The dictionaries to add.</param>
    private void AddMatchingDictionaries(DictionaryInfo[] matchingDictionaries)
    {
        matchingDictionaries.ForEach(x => Dictionaries.Add(x));
    }

    /// <summary>
    ///     Called when the ToLanguage property changes
    ///     Logs the change in target language
    /// </summary>
    /// <param name="value">The new target language value</param>
    partial void OnToLanguageChanged(ILanguage value)
    {
        UpdateDictionaryAvailability(); // Update dictionary availability based on the new target language
        Log.Debug("The target language has been changed to: {Name}",
            value.Name); // Log the change in target language
    }
}