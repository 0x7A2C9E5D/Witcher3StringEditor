using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using HanumanInstitute.MvvmDialogs;
using iNKORE.UI.WPF.DragDrop;
using Microsoft.Extensions.DependencyInjection;
using Witcher3StringEditor.Contracts.RecentFiles;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.ShellIntegration;
using Witcher3StringEditor.Glossaries;
using Witcher3StringEditor.Models;
using Witcher3StringEditor.Serialization.Serializers;
using Witcher3StringEditor.Translators;

namespace Witcher3StringEditor.ViewModels;

/// <summary>
///     Main window view model for the Witcher 3 String Editor application
///     Handles file operations, UI commands, and coordination between services and dialogs
/// </summary>
/// <remarks>
///     Split by responsibility into sibling partial files: document state and command availability (State), file
///     commands (FileOperations), the file dialog and the readable formats (FileDialog), editing and merging
///     (Editing), paging and search (Paging), dialogs (Dialogs), shell commands (Shell), drag and drop (DragDrop),
///     messenger wiring (Messages) and window events (Window)
/// </remarks>
internal partial class MainWindowViewModel : ObservableObject, IDropTarget
{
    // Dependency services
    private readonly IAppLinksService appLinksService; // Get application links service
    private readonly IDialogService dialogService; // Get dialog service
    private readonly IFolderOpenService folderOpenService; // Get folder open service
    private readonly IGlossaryManager glossaryManager; // Get glossary manager
    private readonly IW3StringSerializerCoordinator iw3StringSerializer; // Get iw3StringSerializer service
    private readonly IRecentFilesService recentFilesService; // Get recent files service
    private readonly IServiceProvider serviceProvider; // Get service provider
    private readonly ISettingsManagerService settingsManagerService; // Get settings manager service
    private readonly ITranslatorProviderService translatorProviderService; // Get translator provider service


    /// <summary>
    ///     Initializes a new instance of the MainWindowViewModel class
    /// </summary>
    /// <param name="appLinksService">The service that opens the application's external web pages</param>
    /// <param name="dialogService">The dialog service used to show dialogs</param>
    /// <param name="folderOpenService">The service that opens local folders in the file manager</param>
    /// <param name="recentFilesService">The service that tracks the recently opened files</param>
    /// <param name="settingsManagerService">The service that manages the application settings</param>
    /// <param name="serviceProvider">The service provider used to resolve dialog view models and services</param>
    /// <param name="translatorProviderService">The service that provides the available translators</param>
    /// <param name="iw3StringSerializer">The serializer that reads and writes The Witcher 3 string files</param>
    public MainWindowViewModel(
        IAppLinksService appLinksService,
        IDialogService dialogService,
        IFolderOpenService folderOpenService,
        IRecentFilesService recentFilesService,
        ISettingsManagerService settingsManagerService,
        IServiceProvider serviceProvider,
        ITranslatorProviderService translatorProviderService,
        IW3StringSerializerCoordinator iw3StringSerializer)
    {
        this.appLinksService = appLinksService;
        this.dialogService = dialogService;
        this.folderOpenService = folderOpenService;
        this.recentFilesService = recentFilesService;
        this.settingsManagerService = settingsManagerService;
        this.serviceProvider = serviceProvider;
        this.translatorProviderService = translatorProviderService;
        this.iw3StringSerializer = iw3StringSerializer;
        // Resolve the glossary manager at startup and let it read the glossary directory in the
        // background: the window opens without waiting, and the glossary entry points await the load.
        glossaryManager = serviceProvider.GetRequiredService<IGlossaryManager>();
        _ = glossaryManager.InitializeAsync();
        PageSize = AppSettings.PageSize; // Set page size
        IsSupportGlossary =
            AppSettings.Translator == "MicrosoftTranslator"; // Set glossary support based on translator
        InitializeDocumentState(); // Wire the document state machine before any message can open a file
        RegisterMessengerHandlers(); // Register all message handlers
    }

    /// <summary>
    ///     Gets or sets the collection of The Witcher 3 string items
    ///     Command availability is refreshed by the document state partial file
    /// </summary>
    [ObservableProperty]
    public partial ObservableCollection<W3StringItem>? W3StringItems { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether the selected translator supports glossaries
    ///     Updated when the translator setting changes
    /// </summary>
    [ObservableProperty]
    public partial bool IsSupportGlossary { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether an update is available
    /// </summary>
    [ObservableProperty]
    public partial bool IsUpdateAvailable { get; set; }

    /// <summary>
    ///     Gets or sets the output folder path
    ///     Notifies OpenWorkingFolderCommand when this property changes
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenWorkingFolderCommand))]
    // Resharper disable once MemberCanBeMadeStatic.Local
    private partial string OutputFolder { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the page size
    /// </summary>
    [ObservableProperty]
    public partial int PageSize { get; private set; }

    /// <summary>
    ///     Gets the application settings
    /// </summary>
    private IAppSettings AppSettings =>
        settingsManagerService.AppSettings; // Read the current settings from the settings manager
}