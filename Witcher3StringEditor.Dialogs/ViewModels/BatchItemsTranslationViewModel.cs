using CommunityToolkit.Mvvm.ComponentModel;
using GTranslate.Translators;
using HanumanInstitute.MvvmDialogs;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.Translators;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Dialogs.ViewModels.States;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     ViewModel for batch translation operations
///     Handles translation of multiple items with start and end index controls
///     Inherits from TranslationViewModelBase to share common translation functionality
/// </summary>
// ReSharper disable once ClassWithVirtualMembersNeverInherited.Global
public sealed partial class BatchItemsTranslationViewModel : TranslationViewModelBase
{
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
        // Keep the glossary capable translator (if any) and observe language changes for glossary availability
        glossaryTranslator = translator as IGlossaryTranslator;
        PropertyChanged += OnTranslationPropertyChanged;
        StartIndex = startIndex; // Set start index
        EndIndex = MaxValue = W3StringItems.Count; // Set end index and maximum value
        _ = UpdateGlossaryAvailabilityAsync(); // Load glossary support after the base constructor completes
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
        // Start and Cancel are available exactly when the opposite busy state applies
        StartCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    ///     Disposes the view model, unsubscribing from property changes and clearing the selected glossary
    /// </summary>
    /// <returns>A task that represents the asynchronous dispose operation</returns>
    public override async ValueTask DisposeAsync()
    {
        // Stop listening for property changes and let the base class cancel and release resources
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
}