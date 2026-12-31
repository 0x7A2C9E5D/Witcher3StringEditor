using CommunityToolkit.Mvvm.Input;
using GTranslate;
using GTranslate.Translators;
using Serilog;
using Witcher3StringEditor.Contracts.W3Strings;

namespace Witcher3StringEditor.Dialogs.ViewModels;

public sealed partial class BatchItemsTranslationViewModel
{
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
            // Make sure the translator uses the glossary chosen by the user before any item is sent
            await UseSelectedGlossaryAsync();

            foreach (var item in items)
            {
                // Stop between items as soon as cancellation is requested
                cancellationToken.ThrowIfCancellationRequested();

                var success = await ProcessSingleItemWithCancellation(
                    item, toLanguage, fromLanguage, cancellationToken);

                // Track the outcome in the progress counters
                if (success)
                    SuccessCount++;
                else
                    FailureCount++;

                PendingCount--; // The item is no longer pending either way
            }
        }
        catch (OperationCanceledException ex)
        {
            // Cancellation ends the loop early; the remaining items stay pending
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
        // Only the first 30 characters are logged so the content stays short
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
        // Ask the translator for the translated text
        var translation = (await translator.TranslateAsync(text, tLanguage, fLanguage)).Translation;

        // An empty answer counts as a failure and is logged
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
        // A translation is only usable when it contains non-whitespace text
        return !string.IsNullOrWhiteSpace(translation);
    }

    /// <summary>
    ///     Logs an error when a translation returns empty data
    /// </summary>
    /// <param name="translatorName">The name of the translator that returned empty data</param>
    private static void LogEmptyTranslationResult(string translatorName)
    {
        // Record which translator produced the empty result
        Log.Warning("The translator: {Name} returned empty data",
            translatorName);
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