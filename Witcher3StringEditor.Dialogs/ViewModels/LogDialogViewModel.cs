using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.Input;
using HanumanInstitute.MvvmDialogs;
using Serilog.Events;
using Witcher3StringEditor.Contracts.Logging;
using Witcher3StringEditor.Contracts.ShellIntegration;
using Witcher3StringEditor.Dialogs.Models;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Shared.Application;
using Witcher3StringEditor.Shared.Extensions;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     ViewModel for the log dialog window
///     Manages the display of log events in the UI and subscribes to the log access service for new events
///     Implements IModalDialogViewModel to support dialog result handling
/// </summary>
public sealed partial class LogDialogViewModel
    : DisposableViewModel, IModalDialogViewModel
{
    /// <summary>
    ///     The service that opens the application's external web pages
    /// </summary>
    private readonly IAppLinksService appLinksService;

    /// <summary>
    ///     The dialog service used to show notification messages
    /// </summary>
    private readonly IDialogService dialogService;

    /// <summary>
    ///     The service that opens the log directory in the file manager
    /// </summary>
    private readonly IFolderOpenService folderOpenService;

    /// <summary>
    ///     The log access service feeding new log events to this view model
    /// </summary>
    private readonly ILogAccessService logAccessService;

    /// <summary>
    ///     The service that removes old log files
    /// </summary>
    private readonly ILogCleanupService logCleanupService;

    /// <summary>
    ///     Initializes a new instance of the LogDialogViewModel class
    /// </summary>
    /// <param name="logAccessService">The log access service</param>
    /// <param name="logCleanupService">The log cleanup service</param>
    /// <param name="folderOpenService">The folder open service</param>
    /// <param name="appLinksService">The application links service</param>
    /// <param name="dialogService">The dialog service</param>
    public LogDialogViewModel(ILogAccessService logAccessService, ILogCleanupService logCleanupService,
        IFolderOpenService folderOpenService, IAppLinksService appLinksService, IDialogService dialogService)
    {
        // Store the injected services for later commands and disposal
        this.logAccessService = logAccessService;
        this.logCleanupService = logCleanupService;
        this.folderOpenService = folderOpenService;
        this.appLinksService = appLinksService;
        this.dialogService = dialogService;
        // Take the history and register for new events in one step: an event is either in the returned
        // history or delivered to OnLogAdded afterward, so the view never shows one twice nor misses one
        foreach (var logEvent in logAccessService.Subscribe(OnLogAdded))
            LogEvents.Add(new LogEventItemModel(logEvent));
    }

    /// <summary>
    ///     Gets the collection of log events for display in the UI
    /// </summary>
    public ObservableCollection<LogEventItemModel> LogEvents { get; } = [];

    /// <summary>
    ///     Gets the dialog result value
    ///     Returns true to indicate that the dialog was closed successfully
    /// </summary>
    public bool? DialogResult => true;

    /// <summary>
    ///     Handles a log event delivered by the log access service
    ///     Appends it to the UI collection on the UI thread, because the service raises the event on the thread
    ///     that wrote the log and the collection is bound to the grid
    /// </summary>
    /// <param name="logEvent">The log event to display</param>
    private void OnLogAdded(LogEvent logEvent)
    {
        // Log events arrive on the thread that wrote the log, so the collection is updated on the UI thread
        Application.Current.Dispatcher.BeginInvoke(() => LogEvents.Add(new LogEventItemModel(logEvent)));
    }

    /// <summary>
    ///     Opens the log folder
    /// </summary>
    [RelayCommand]
    private void OpenLogFolder()
    {
        folderOpenService.Open(AppPaths.LogDirectory); // Open the log folder.
    }

    /// <summary>
    ///     Cleans up old log files and shows the result
    /// </summary>
    /// <returns>A task that completes after the cleanup notification is shown</returns>
    [RelayCommand]
    private async Task CleanupLogs()
    {
        logCleanupService.Cleanup(); // Delete all log files except the most recently written one.
        await dialogService.MessageBoxNotifyAsync(this, Strings.LogsCleanedMessage,
            Strings.LogCleanupCaption); // Tell the user that the log files have been cleaned.
    }

    /// <summary>
    ///     Opens the NexusMods bugs page where issues can be reported
    /// </summary>
    [RelayCommand]
    private void ReportBug()
    {
        appLinksService.OpenBugsPage(); // Open the bugs page.
    }

    /// <summary>
    ///     Releases the resources used by the LogDialogViewModel
    ///     Unsubscribes from the log access service to prevent memory leaks
    /// </summary>
    /// <param name="disposing">True to release both managed and unmanaged resources; false to release only unmanaged resources</param>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing); // Call the base class's Dispose method
        if (!disposing) return; // Only unsubscribe from events when disposing managed resources
        // Unsubscribe from new log events to prevent memory leaks when dialog is closed
        logAccessService.Unsubscribe(OnLogAdded);
    }
}
