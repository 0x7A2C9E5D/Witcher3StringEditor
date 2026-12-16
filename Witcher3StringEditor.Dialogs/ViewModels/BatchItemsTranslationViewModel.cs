using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GTranslate;
using GTranslate.Translators;
using HanumanInstitute.MvvmDialogs;
using Serilog;
using Syncfusion.Data.Extensions;
using Witcher3StringEditor.Contracts.Dictionaries;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.Translators;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Dialogs.ViewModels.States;
using Witcher3StringEditor.Locales;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     ViewModel for batch translation operations
///     Handles translation of multiple items with start and end index controls
///     Inherits from TranslationViewModelBase to share common translation functionality
/// </summary>
// ReSharper disable once ClassWithVirtualMembersNeverInherited.Global
public sealed partial class BatchItemsTranslationViewModel : TranslationViewModelBase
{
    private readonly IGlossaryTranslator? glossaryTranslator;

    /// <summary>
    ///     Initializes a new instance of the BatchItemsTranslationViewModel class
    /// </summary>
    /// <param name="appSettings">Application settings service</param>
    /// <param name="translator">Translation service</param>
    /// <param name="w3StringItems">Collection of items to translate</param>
    /// <param name="startIndex">Initial start index for translation</param>
    /// <param name="dialogService">Dialog service used to inform or question the user</param>
    public BatchItemsTranslationViewModel(IAppSettings appSettings, ITranslator translator,
        IReadOnlyList<ITrackableW3StringItem> w3StringItems, int startIndex,
        IDialogService dialogService) : base(appSettings, translator,
        w3StringItems, dialogService)
    {
        glossaryTranslator = translator as IGlossaryTranslator;
        PropertyChanged += OnTranslationPropertyChanged;
        StartIndex = startIndex; // Set start index
        EndIndex = MaxValue = W3StringItems.Count; // Set end index and maximum value
        UpdateDictionaryAvailability(); // Initialize glossary support after the base constructor completes
    }

    /// <summary>
    ///     Gets or sets the end index for batch translation
    /// </summary>
    [ObservableProperty]
    public partial int EndIndex { get; set; }

    /// <summary>
    ///     Gets or sets the minimum value for the end index (based on start index)
    /// </summary>
    [ObservableProperty]
    public partial int EndIndexMin { get; set; }

    /// <summary>
    ///     Gets or sets the count of failed translations
    /// </summary>
    [ObservableProperty]
    public partial int FailureCount { get; private set; }

    /// <summary>
    ///     Gets or sets the maximum value for indices (typically the total item count)
    /// </summary>
    [ObservableProperty]
    // Resharper disable once PropertyCanBeMadeInitOnly.Local
    public partial int MaxValue { get; private set; }

    /// <summary>
    ///     Gets or sets the count of pending translations
    /// </summary>
    [ObservableProperty]
    public partial int PendingCount { get; private set; }

    /// <summary>
    ///     Gets or sets the start index for batch translation
    /// </summary>
    [ObservableProperty]
    public partial int StartIndex { get; set; }

    /// <summary>
    ///     Gets or sets the count of successful translations
    /// </summary>
    [ObservableProperty]
    public partial int SuccessCount { get; private set; }

    /// <summary>
    ///     Gets or sets a value indicating whether glossary support is available for the current languages
    /// </summary>
    [ObservableProperty]
    public partial bool IsDictionarySupported { get; set; }

    /// <summary>
    ///     Gets or sets the selected glossary
    /// </summary>
    [ObservableProperty]
    public partial DictionaryInfo? SelectedDictionary { get; set; }

    /// <summary>
    ///     Gets the available glossaries
    /// </summary>
    public ObservableCollection<DictionaryInfo> Dictionaries { get; } = [];

    private DictionaryInfo NoneDictionary { get; } = new(
        string.Empty,
        Strings.NoDictionary,
        string.Empty,
        CultureInfo.GetCultureInfo("en"),
        CultureInfo.GetCultureInfo("en"),
        0);

    /// <summary>
    ///     Gets a value indicating whether the Cancel command can be executed
    ///     Cancel is available when a translation operation is in progress
    /// </summary>
    private bool CanCancel => IsBusy;

    /// <summary>
    ///     Gets a value indicating whether the Start command can be executed
    ///     Start is available when no translation operation is in progress
    /// </summary>
    private bool CanStart => !IsBusy;

    /// <summary>
    ///     Called when the translation activity state changes
    ///     Refreshes the Start and Cancel commands that depend on the busy state
    /// </summary>
    private protected override void OnTranslationStateChanged(TranslationActivityState previous,
        TranslationActivityState current)
    {
        StartCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    ///     Handles translation language changes raised by the base view model.
    /// </summary>
    private void OnTranslationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FormLanguage) or nameof(ToLanguage))
            UpdateDictionaryAvailability();
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        PropertyChanged -= OnTranslationPropertyChanged;
        await base.DisposeAsync();
        glossaryTranslator?.ClearGlossary(); // Do not carry the selected glossary into another view model
    }

    /// <summary>
    ///     Called when the StartIndex property changes
    ///     Updates the minimum end index and resets translation counts if not busy
    /// </summary>
    /// <param name="value">The new start index value</param>
    partial void OnStartIndexChanged(int value)
    {
        EndIndexMin = value > MaxValue ? MaxValue : value; // Update the minimum end index
        if (!IsBusy) ResetTranslationCounts(); // Reset translation counts if not busy
    }

    /// <summary>
    ///     Called when the EndIndex property changes
    ///     Resets translation counts if not busy
    /// </summary>
    /// <param name="value">The new end index value</param>
    // ReSharper disable once UnusedParameterInPartialMethod
    partial void OnEndIndexChanged(int value)
    {
        if (!IsBusy) ResetTranslationCounts(); // Reset translation counts if not busy
    }

    /// <summary>
    ///     Resets the translation counters (success, failure, pending)
    /// </summary>
    private void ResetTranslationCounts()
    {
        SuccessCount = 0; // Reset success count
        FailureCount = 0; // Reset failure count
        PendingCount = EndIndex - StartIndex + 1; // Reset pending count
    }

    /// <summary>
    ///     Starts the batch translation process
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task Start()
    {
        if (IsBusy) return; // Guard against a second start while a batch is running
        BeginTranslation(); // Enter the translating activity state
        try
        {
            await ExecuteBatchTranslation(); // Execute the batch translation process
            if (CancellationTokenSource?.IsCancellationRequested == true && PendingCount > 0)
                CancelTranslation(); // The user canceled before every item was processed
            else
                CompleteTranslation(FailureCount > 0); // Finish with or without failures
        }
        catch (OperationCanceledException ex)
        {
            Log.Warning(ex, "Batch translation was cancelled by the user");
            CancelTranslation();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Batch translation failed");
            FailTranslation();
        }
    }

    /// <summary>
    ///     Executes the batch translation process
    ///     Sets up the cancellation token and processes the selected range of items
    /// </summary>
    private async Task ExecuteBatchTranslation()
    {
        ResetTranslationCounts(); // Reset counters for success, failure, and pending items
        CancellationTokenSource?.Dispose(); // Dispose of any existing cancellation token source
        CancellationTokenSource = new CancellationTokenSource(); // Create a new cancellation token source
        await ProcessTranslationItems(W3StringItems.Skip(StartIndex - 1).Take(PendingCount), // Process selected items
            ToLanguage, FormLanguage, CancellationTokenSource.Token);
        Log.Information("Batch translation finished. Succeeded: {SuccessCount}, Failed: {FailureCount}",
            SuccessCount, FailureCount); // Log the batch result summary
    }

    /// <summary>
    ///     Processes a collection of items for translation within the specified range
    ///     Iterates through each item, attempts translation, and updates success/failure/pending counts
    ///     Supports cancellation via the provided cancellation token
    /// </summary>
    /// <param name="items">The enumerable collection of trackable string items to translate</param>
    /// <param name="toLanguage">The target language code for translation</param>
    /// <param name="fromLanguage">The source language code of the original text</param>
    /// <param name="cancellationToken">Cancellation token to monitor for cancellation requests during processing</param>
    /// <remarks>
    ///     This method applies the selected glossary before processing.
    ///     It updates SuccessCount, FailureCount, and PendingCount properties as each item is processed.
    ///     Throws OperationCanceledException if cancellation is requested.
    /// </remarks>
    private async Task ProcessTranslationItems(IEnumerable<ITrackableW3StringItem> items, ILanguage toLanguage,
        ILanguage fromLanguage,
        CancellationToken cancellationToken)
    {
        try
        {
            await BindSelectedGlossaryAsync();

            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var success = await ProcessSingleItemWithCancellation(
                    item, toLanguage, fromLanguage, cancellationToken);

                if (success)
                    SuccessCount++;
                else
                    FailureCount++;

                PendingCount--;
            }
        }
        catch (OperationCanceledException ex)
        {
            Log.Warning(ex, "Batch translation was cancelled by the user");
        }
    }

    /// <summary>
    ///     Processes a single item for translation with cancellation support
    ///     Translates the text and updates the item
    /// </summary>
    /// <param name="item">The trackable string item to translate</param>
    /// <param name="toLanguage">The target language for translation</param>
    /// <param name="fromLanguage">The source language of the text</param>
    /// <param name="cancellationToken">Token to monitor for cancellation requests</param>
    /// <returns>True if the translation was successful, false otherwise</returns>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled</exception>
    private async Task<bool> ProcessSingleItemWithCancellation(
        ITrackableW3StringItem item,
        ILanguage toLanguage,
        ILanguage fromLanguage,
        CancellationToken cancellationToken)
    {
        var text = item.Text;

        try
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            // Start the translation task and wait for it to complete or for cancellation to be requested
            var translateTask = TranslateItem(Translator, text, toLanguage, fromLanguage);
            if (!await WaitWithCancellationAsync(translateTask, cancellationToken))
                throw new OperationCanceledException();

            var (success, translation) = await translateTask;

            if (!success) return false;
            item.Text = translation;
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Translation failed: {Text}", GetLogSafeTextSnippet(text));
            return false;
        }
    }

    /// <summary>
    ///     Gets a safe snippet of the text for logging purposes to avoid exposing sensitive or overly long content
    /// </summary>
    /// <param name="text">The original text to truncate</param>
    /// <returns>The first 30 characters of the text, or the entire text if it is shorter than 30 characters</returns>
    private static string GetLogSafeTextSnippet(string text)
    {
        return text[..Math.Min(30, text.Length)];
    }

    /// <summary>
    ///     Translates the specified text using the provided translator and languages
    /// </summary>
    /// <param name="translator">The translation service to use for translating the text</param>
    /// <param name="text">The source text to be translated</param>
    /// <param name="tLanguage">The target language code for the translation</param>
    /// <param name="fLanguage">The source language code of the original text</param>
    /// <returns>A tuple containing a success flag and the translated text (or empty string if failed)</returns>
    private static async Task<(bool, string)> TranslateItem(
        ITranslator translator, string text, ILanguage tLanguage, ILanguage fLanguage)
    {
        var translation = (await translator.TranslateAsync(text, tLanguage, fLanguage)).Translation;

        if (IsTranslationValid(translation))
            return (true, translation);

        LogEmptyTranslationResult(translator.Name);
        return (false, string.Empty);
    }

    /// <summary>
    ///     Checks if a translation result is valid (not null or whitespace)
    /// </summary>
    /// <param name="translation">The translation result to check</param>
    /// <returns>True if the translation is valid, false otherwise</returns>
    private static bool IsTranslationValid(string translation)
    {
        return !string.IsNullOrWhiteSpace(translation);
    }

    /// <summary>
    ///     Logs an error when a translation returns empty data
    /// </summary>
    /// <param name="translatorName">The name of the translator that returned empty data</param>
    private static void LogEmptyTranslationResult(string translatorName)
    {
        Log.Warning("The translator: {Name} returned empty data",
            translatorName);
    }

    /// <summary>
    ///     Applies the currently selected glossary to the translator before translating.
    /// </summary>
    private async Task BindSelectedGlossaryAsync()
    {
        if (glossaryTranslator is null || SelectedDictionary is null) return;
        if (!IsDictionarySupported || SelectedDictionary == NoneDictionary)
        {
            glossaryTranslator.ClearGlossary();
            return;
        }

        await glossaryTranslator.UseGlossaryAsync(SelectedDictionary).ConfigureAwait(false);
    }

    /// <summary>
    ///     Checks whether glossary support is available for the current source language.
    /// </summary>
    private bool IsDictionaryAvailable()
    {
        var sourceLanguage = CultureInfo.GetCultureInfo(FormLanguage.ISO6391);
        return glossaryTranslator?.IsGlossarySupported(sourceLanguage) == true;
    }

    /// <summary>
    ///     Updates glossary availability and reloads the available glossaries.
    /// </summary>
    private void UpdateDictionaryAvailability()
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (glossaryTranslator is null || ToLanguage is null) return;
        IsDictionarySupported = IsDictionaryAvailable();
        if (!IsDictionarySupported) return;
        LoadDictionaries();
    }

    /// <summary>
    ///     Loads glossaries for the current target language.
    /// </summary>
    private void LoadDictionaries()
    {
        ResetDictionaries();
        var targetLanguage = CultureInfo.GetCultureInfo(ToLanguage.ISO6391);
        var matchingDictionaries = glossaryTranslator!.FindGlossaries(targetLanguage).ToArray();
        AddMatchingDictionaries(matchingDictionaries);

        Log.Information(
            "Dictionary availability has been updated. Is supported: {IsSupported}. Found {Count} matching dictionaries for target language: {W3Language}",
            IsDictionarySupported, matchingDictionaries.Length, ToLanguage.Name);
    }

    /// <summary>
    ///     Initializes the glossary collection with the "None" entry.
    /// </summary>
    private void ResetDictionaries()
    {
        Dictionaries.Clear();
        Dictionaries.Add(NoneDictionary);
        SelectedDictionary = NoneDictionary;
    }

    /// <summary>
    ///     Adds matching glossaries to the collection.
    /// </summary>
    private void AddMatchingDictionaries(DictionaryInfo[] matchingDictionaries)
    {
        matchingDictionaries.ForEach(x => Dictionaries.Add(x));
    }

    /// <summary>
    ///     Cancels the ongoing translation operation
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCancel))]
    private async Task Cancel()
    {
        RequestTranslationCancellation(); // Enter the cancelling state
        if (CancellationTokenSource is not null) // Check if cancellation token source exists
            await CancellationTokenSource.CancelAsync(); // Cancel the operation
    }
}