using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using HanumanInstitute.MvvmDialogs;
using Serilog;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Serialization.Serializers;
using Witcher3StringEditor.Shared.Extensions;
using Witcher3StringEditor.Shared.Messaging;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     ViewModel for the save dialog window
///     Handles saving The Witcher 3 string items to a file with specified settings
///     Implements IModalDialogViewModel for dialog result handling and ICloseable for close notifications
/// </summary>
public partial class SaveDialogViewModel
    : ObservableObject, IModalDialogViewModel, ICloseable
{
    /// <summary>
    ///     The application settings used to read and remember the save preferences
    /// </summary>
    private readonly IAppSettings appSettings;

    /// <summary>
    ///     The dialog service used to inform the user about the result of the save operation
    /// </summary>
    private readonly IDialogService dialogService;

    /// <summary>
    ///     The iw3StringSerializer used to save The Witcher 3 string items
    /// </summary>
    private readonly IW3StringSerializerCoordinator iw3StringSerializer;

    /// <summary>
    ///     The collection of The Witcher 3 string items to save
    /// </summary>
    private readonly IReadOnlyList<IW3StringItem> w3StringItems;

    /// <summary>
    ///     Initializes a new instance of the SaveDialogViewModel class
    /// </summary>
    /// <param name="appSettings">Application settings to get preferred language and file type</param>
    /// <param name="iw3StringSerializer">The iw3StringSerializer to use for saving the items</param>
    /// <param name="dialogService">The dialog service used to report the result of the save operation</param>
    /// <param name="w3StringItems">The collection of The Witcher 3 string items to save</param>
    /// <param name="outputDirectory">The initial output directory for saving</param>
    public SaveDialogViewModel(IAppSettings appSettings, IW3StringSerializerCoordinator iw3StringSerializer,
        IDialogService dialogService,
        IReadOnlyList<IW3StringItem> w3StringItems, string outputDirectory)
    {
        // Store the injected dependencies and the initial output directory
        OutputDirectory = outputDirectory;
        this.w3StringItems = w3StringItems;
        this.iw3StringSerializer = iw3StringSerializer;
        this.dialogService = dialogService;
        this.appSettings = appSettings;
        // Pre-select the language, file format and encoding remembered in the settings
        TargetW3Language = appSettings.PreferredW3Language;
        TargetW3StringFileFormat = appSettings.PreferredW3StringFileType;
        TargetEncoding = appSettings.PreferredW3StringsEncoding;
    }

    /// <summary>
    ///     Gets the payload encodings the user can choose from
    /// </summary>
    public IReadOnlyList<Encoding> Encodings { get; } = [Encoding.Unicode, Encoding.UTF8];

    /// <summary>
    ///     Gets or sets the payload encoding written for W3Strings files
    /// </summary>
    [ObservableProperty]
    public partial Encoding TargetEncoding { get; set; }

    /// <summary>
    ///     Gets or sets the output directory where the file will be saved
    /// </summary>
    [ObservableProperty]
    // Resharper disable once MemberCanBeMadeStatic.Local
    // Resharper disable once PropertyCanBeMadeInitOnly.Local
    private partial string OutputDirectory { get; set; }

    /// <summary>
    ///     Gets or sets the target file format for the save operation
    /// </summary>
    [ObservableProperty]
    public partial W3StringFileFormat TargetW3StringFileFormat { get; set; }

    /// <summary>
    ///     Gets or sets the target language for the save operation
    /// </summary>
    [ObservableProperty]
    public partial W3Language TargetW3Language { get; set; }

    /// <summary>
    ///     Event that is raised when the dialog requests to be closed
    /// </summary>
    public event EventHandler? RequestClose;

    /// <summary>
    ///     Gets the dialog result value
    ///     True if the save operation was successful, false if canceled
    /// </summary>
    public bool? DialogResult { get; private set; }

    /// <summary>
    ///     Handles the save action
    ///     Serializes The Witcher 3 string items to a file with the specified settings
    /// </summary>
    [RelayCommand]
    private async Task Save()
    {
        Log.Information("Saving {Count} item(s) to {Directory} as {W3StringFileFormat} ({W3Language})",
            w3StringItems.Count, OutputDirectory, TargetW3StringFileFormat, TargetW3Language);
        if (TargetW3StringFileFormat == W3StringFileFormat.W3Strings)
        {
            Log.Information("W3Strings payload encoding: {Encoding}",
                TargetEncoding.WebName); // Log the chosen encoding
            appSettings.PreferredW3StringsEncoding = TargetEncoding; // Remember the chosen encoding
        }

        var saveResult = await iw3StringSerializer.Serialize(w3StringItems,
            new W3StringSerializationOptions // Serialize items
            {
                OutputDirectory = OutputDirectory, // Set output directory
                TargetW3StringFileFormat = TargetW3StringFileFormat, // Set the file format
                TargetW3Language = TargetW3Language, // Set language
                Encoding = TargetEncoding // Set the payload encoding
            });
        if (saveResult)
        {
            Log.Information("Save completed successfully");
            // Tell the main window that the items on disk now match the in-memory document
            WeakReferenceMessenger.Default.Send(new ValueChangedMessage<bool>(true), MessageTokens.DocumentSaved);
        }
        else
        {
            Log.Warning("Save failed, see the iw3StringSerializer error log above for details");
        }

        await dialogService.MessageBoxNotifyAsync(this, saveResult ? Strings.SaveSuccess : Strings.SaveFailure,
            Strings.SaveResult, saveResult ? MessageBoxIcon.Information : MessageBoxIcon.Error); // Report the result
        DialogResult = true; // Set dialog result
        RequestClose?.Invoke(this, EventArgs.Empty); // Close the dialog
    }

    /// <summary>
    ///     Handles the cancel action
    ///     Sets the dialog result to false and requests the dialog to close
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        DialogResult = false; // Mark the save operation as canceled
        RequestClose?.Invoke(this, EventArgs.Empty); // Ask the dialog window to close
    }
}