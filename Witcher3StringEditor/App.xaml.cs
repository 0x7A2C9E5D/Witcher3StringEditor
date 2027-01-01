using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using CommunityToolkit.Mvvm.DependencyInjection;
using GTranslate.Translators;
using HanumanInstitute.MvvmDialogs;
using HanumanInstitute.MvvmDialogs.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Syncfusion.Licensing;
using Witcher3StringEditor.Cluster;
using Witcher3StringEditor.Cluster.Discovery;
using Witcher3StringEditor.Cluster.Runtime;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.Logging;
using Witcher3StringEditor.Contracts.RecentFiles;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.ShellIntegration;
using Witcher3StringEditor.Dialogs.ViewModels;
using Witcher3StringEditor.Dialogs.Views;
using Witcher3StringEditor.Glossaries;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Logging;
using Witcher3StringEditor.Models;
using Witcher3StringEditor.Serializers;
using Witcher3StringEditor.Serializers.Abstractions;
using Witcher3StringEditor.Services;
using Witcher3StringEditor.Shared.Application;
using Witcher3StringEditor.Translators;
using Witcher3StringEditor.ViewModels;
using Witcher3StringEditor.Views;
using MessageBox = iNKORE.UI.WPF.Modern.Controls.MessageBox;

namespace Witcher3StringEditor;

/// <summary>
///     Interaction logic for App.xaml
///     Main application class that handles startup, initialization, and shutdown processes
/// </summary>
public sealed partial class App
{
    private bool initialized; // Flag to indicate whether the startup got as far as holding resources to release
    private bool startupFailureReported; // Flag to indicate that a startup failure was already shown to the user

    /// <summary>
    ///     Handles the startup of the application.
    ///     Every launch is an independent instance; a file passed on the command line is opened
    ///     in this instance, while shared records are converged with other instances via the cluster.
    /// </summary>
    /// <param name="e">Startup event arguments</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        // Set up logging before anything else: the full pipeline also feeds the in-app log view and
        // depends on the service container, so failures before that point would otherwise be lost.
        InitializeEarlyLogging();

        // The whole startup is guarded here, because InitializeApplication installs the dispatcher
        // handler that swallows exceptions: from that point on, a failure would never reach the
        // caller, and WPF would keep the message loop running with no window shown and nothing to
        // close, which is a process the user can neither see nor quit.
        try
        {
            InitializeServices();
            var startupFileService = Ioc.Default.GetRequiredService<IStartupFileService>();
            var filePath = startupFileService.GetStartupFile(e.Args);
            InitializeApplication();
            if (filePath is not null)
                startupFileService.OpenFile(filePath);
        }
        catch (Exception ex)
        {
            ReportStartupFailure(ex);
        }
    }

    /// <summary>
    ///     Reports a startup failure to the user and shuts the application down with a failing exit code
    /// </summary>
    /// <param name="exception">The exception that stopped the startup</param>
    // CA1863 suggests caching the format template as a CompositeFormat, but the template is
    // localized and the UI culture can change at runtime: a cache would pin it to one language.
    // This is a cold path (startup failure only), so the repeated parse cost is irrelevant.
    [SuppressMessage("Performance", "CA1863:Use 'CompositeFormat'",
        Justification = "The format template is localized; caching would pin it to one language.")]
    private void ReportStartupFailure(Exception exception)
    {
        startupFailureReported = true;
        Log.Error(exception, "Application failed to start");
        // The message box is the only window on this path: with the default OnLastWindowClose, closing
        // it would start a shutdown with exit code 0, and the Shutdown(1) below would then hit the
        // "already shutting down" early return and lose the exit code. Pin the mode so this method owns
        // the shutdown and the failing code is the one that reaches the process.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        MessageBox.Show(
            string.Format(CultureInfo.CurrentCulture, Strings.StartupFailedMessage, exception.Message),
            Strings.StartupFailedCaption, MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    /// <summary>
    ///     Initializes the application components
    ///     Sets up exception handling, settings, logging, and culture
    /// </summary>
    private void InitializeApplication()
    {
        InitializeLogging(); // Setup logging system
        SetupExceptionHandling(); // Setup global exception handling
        InitializeCulture(); // Initialize culture
        RegisterSyncfusionLicense(); // Register Syncfusion license for UI components
        LogStartupInfo(); // Log startup information
        StartClusterRuntime(); // Join the local cluster for shared record replication
        // Set before the window is shown: the settings are loaded and the cluster is running by now,
        // so OnExit has something to save and to stop even when showing the main window fails. A
        // failure earlier leaves the instance uninitialized, and OnExit must not touch services it
        // never got from a container that may not even have been configured.
        initialized = true;
        ShowMainWindow(); // Show the main window
    }

    /// <summary>
    ///     Starts the peer runtime that synchronizes recent files and backups between instances.
    /// </summary>
    private static void StartClusterRuntime()
    {
        try
        {
            // The cluster is optional: a failure here must not stop the application from starting
            Ioc.Default.GetRequiredService<IClusterRuntime>().Start();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to start the cluster runtime; records will remain local to this instance");
        }
    }

    /// <summary>
    ///     Logs startup information
    /// </summary>
    private static void LogStartupInfo()
    {
        // The diagnostics service writes the startup details to the log
        Ioc.Default.GetRequiredService<IAppDiagnosticsService>().LogStartupInfo();
    }

    /// <summary>
    ///     Initializes the culture for the application
    /// </summary>
    private static void InitializeCulture()
    {
        var appSettings = Ioc.Default.GetRequiredService<IAppSettings>();
        // The stored language can be one this build cannot use: a settings file edited by hand, or one
        // written by a build that shipped a language this build dropped. Creating such a culture throws
        // before any window exists, so an unusable name falls back to the system language instead, and the
        // fallback is written back so the bad value does not outlive this run.
        var cultureInfo = ResolveConfiguredCulture(appSettings.Language) ??
                          Ioc.Default.GetRequiredService<ICultureResolver>().ResolveCurrentCulture();
        if (appSettings.Language != cultureInfo.Name)
            appSettings.Language = cultureInfo.Name;
        I18NExtension.Culture = cultureInfo;
    }

    /// <summary>
    ///     Resolves the culture for the language name stored in the settings
    /// </summary>
    /// <param name="language">The language name stored in the settings</param>
    /// <returns>The culture, or <c>null</c> when the name is empty, null or unknown</returns>
    private static CultureInfo? ResolveConfiguredCulture(string? language)
    {
        // No stored language means no preference: the caller falls back to the system culture
        if (string.IsNullOrWhiteSpace(language))
            return null;

        try
        {
            // Throws CultureNotFoundException when the name is unknown or not available on this machine
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException ex)
        {
            Log.Warning(ex, "Configured language {Language} is unknown; falling back", language);
            return null;
        }
    }

    /// <summary>
    ///     Shows the main window
    /// </summary>
    private static void ShowMainWindow()
    {
        // Resolve the view model from the container so the window and the rest of the application share it
        var window = new MainWindow
        {
            DataContext = Ioc.Default.GetRequiredService<MainWindowViewModel>()
        };
        window.Show();
    }

    /// <summary>
    ///     Initializes the logging system
    ///     Sets up observers to capture log events
    /// </summary>
    private static void InitializeLogging()
    {
        // The early logger writes to the same file, and a file sink keeps its log file open for
        // itself: the sink configured below cannot open it and would silently write nothing, so
        // everything logged while the application runs would be lost. Closing the early logger
        // first flushes what it captured and hands the file over.
        Log.CloseAndFlush();

        Log.Logger = new LoggerConfiguration().WriteTo.File(Path.Combine(AppPaths.LogDirectory, "log.txt"),
                rollingInterval: RollingInterval.Day, formatProvider: CultureInfo.InvariantCulture)
            .WriteTo.Sink(new DelegateLogEventSink(
                Ioc.Default.GetRequiredService<ILogAccessService>().Add))
            .CreateLogger();
    }

    /// <summary>
    ///     Initializes a file-only logger, so that a failure during startup is still logged
    /// </summary>
    private static void InitializeEarlyLogging()
    {
        // Registering the services constructs none of them and loads no settings, but a failure there
        // would otherwise be invisible: the pipeline that also feeds the in-app log view needs the
        // container, which may not exist yet.
        Log.Logger = new LoggerConfiguration().WriteTo.File(Path.Combine(AppPaths.LogDirectory, "log.txt"),
                rollingInterval: RollingInterval.Day, formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();
    }

    /// <summary>
    ///     Registers the Syncfusion license
    ///     Reads the license from embedded resources and registers it with Syncfusion
    /// </summary>
    private static void RegisterSyncfusionLicense()
    {
        // Read the license from embedded resources
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Witcher3StringEditor.Syncfusion.lic")!;
        using var reader = new StreamReader(stream);
        // Register the license with Syncfusion
        SyncfusionLicenseProvider.RegisterLicense(reader.ReadToEnd());
    }

    /// <summary>
    ///     Sets up global exception handling
    ///     Registers handlers for unhandled exceptions and unobserved task exceptions
    /// </summary>
    private void SetupExceptionHandling()
    {
        // Handle unhandled exceptions on the UI thread
        DispatcherUnhandledException += (_, e) =>
        {
            e.Handled = true;
            if (MainWindow is null)
            {
                if (!startupFailureReported)
                    ReportStartupFailure(e.Exception);
                return;
            }

            var exception = e.Exception;
            Log.Error(exception, "Unhandled exception: {ExceptionMessage}", exception.Message);
        };
        // Handle unobserved task exceptions (background tasks)
        TaskScheduler.UnobservedTaskException += static (_, e) =>
        {
            e.SetObserved();
            var exception = e.Exception;
            Log.Error(exception, "Unobserved task exception: {ExceptionMessage}", exception.Message);
        };
    }

    /// <summary>
    ///     Initializes the dependency injection services
    ///     Registers all services, view models, and other dependencies with the IoC container
    /// </summary>
    private static void InitializeServices()
    {
        // Configure the IoC container with all required services
        Ioc.Default.ConfigureServices(new ServiceCollection()
            .AddLogging(builder => builder.AddSerilog())
            .AddSingleton<IViewLocator, StrongViewLocator>(_ => CreatStrongViewLocator())
            .AddSingleton<ISettingsPersistenceService, SettingsPersistenceService>()
            .AddSingleton<IAppSettings, AppSettings>(_ => Ioc.Default
                .GetRequiredService<ISettingsPersistenceService>().Load<AppSettings>())
            .AddSingleton<ICultureResolver, CultureResolver>()
            .AddSingleton<IBackupService, BackupService>()
            .AddSingleton<IW3StringSerializer, CsvSerializer>()
            .AddSingleton<IW3StringSerializer, ExcelSerializer>()
            .AddSingleton<IW3StringSerializer, W3StringsSerializer>()
            .AddSingleton<IW3StringSerializerCoordinator, W3StringSerializerCoordinator>()
            .AddSingleton<IDialogManager, DialogManager>()
            .AddSingleton<IDialogService, DialogService>()
            .AddSingleton<ILogAccessService, LogAccessService>()
            .AddSingleton<ILogCleanupService, LogCleanupService>()
            .AddSingleton<IGlossaryManager, GlossaryManager>()
            .AddSingleton<IGlossaryProvider, GlossaryProvider>()
            .AddSingleton<IShellLaunchService, ShellLaunchService>()
            .AddSingleton<IFolderOpenService, FolderOpenService>()
            .AddSingleton<IAppLinksService, AppLinksService>()
            .AddSingleton<IFileAssociationService, FileAssociationService>()
            .AddSingleton<IStartupFileService, StartupFileService>()
            .AddSingleton<IInstanceRegistry, InstanceRegistry>()
            .AddSingleton<IClusterLeadership, ClusterLeadership>()
            .AddSingleton<ISharedRecordsCoordinator, SharedRecordsCoordinator>()
            .AddSingleton<IClusterRuntime, ClusterRuntime>()
            .AddScoped<IPlayGameService, PlayGameService>()
            .AddScoped<ICheckUpdateService, CheckUpdateService>()
            .AddTransient<ISettingsManagerService, SettingsManagerService>()
            .AddTransient<ITranslator, MicrosoftGlossaryTranslator>()
            .AddTransient<ITranslator, GoogleTranslator2>()
            .AddTransient<ITranslator, YandexTranslator>()
            .AddTransient<MicrosoftTranslator>()
            .AddSingleton<ITranslatorProviderService, TranslatorProviderService>()
            .AddTransient<IDynamicDictionaryReplacer, AcDynamicDictionaryReplacer>()
            .AddTransient<IGlossaryService, GlossaryService>()
            .AddSingleton<IAppDiagnosticsService, AppDiagnosticsService>()
            .AddSingleton<IRecentFilesService, RecentFilesService>()
            .AddTransient<MainWindowViewModel>()
            .BuildServiceProvider());
    }

    /// <summary>
    ///     Creates and configures the strong view locator
    ///     Registers view models with their corresponding views
    /// </summary>
    /// <returns>The configured StrongViewLocator</returns>
    private static StrongViewLocator CreatStrongViewLocator()
    {
        // Create and configure the view locator
        var viewLocator = new StrongViewLocator();
        // Register all view model to view mappings
        viewLocator.Register<EditDataDialogViewModel, EditDataDialog>();
        viewLocator.Register<DeleteDataDialogViewModel, DeleteDataDialog>();
        viewLocator.Register<BackupDialogViewModel, BackupDialog>();
        viewLocator.Register<SaveDialogViewModel, SaveDialog>();
        viewLocator.Register<LogDialogViewModel, LogDialog>();
        viewLocator.Register<SettingDialogViewModel, SettingsDialog>();
        viewLocator.Register<TranslationDialogViewModel, TranslationDialog>();
        viewLocator.Register<RecentDialogViewModel, RecentDialog>();
        viewLocator.Register<AboutDialogViewModel, AboutDialog>();
        viewLocator.Register<GlossaryManagerDialogViewModel, GlossaryManagerDialog>();
        return viewLocator;
    }

    /// <summary>
    ///     Handles the application exit event
    ///     Saves settings and flushes logs
    ///     The log is closed whatever the steps above did, so the exit phase is never left unflushed
    /// </summary>
    /// <param name="e">Exit event arguments</param>
    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (!initialized) return;
            // Save before the node stops: the persistence service writes the file only on the leader,
            // and the node is no longer a leader once it has been stopped.
            try
            {
                SaveAppSettings(); // Save application settings
            }
            catch (Exception ex)
            {
                // A save that fails must not keep the records below from being flushed.
                Log.Warning(ex, "Failed to save the application settings on exit");
            }

            StopClusterRuntime(); // Flush shared records and leave the cluster
        }
        finally
        {
            Log.Information("Application exited"); // Log application exit
            Log.CloseAndFlush(); // Flush logs
        }
    }

    /// <summary>
    ///     Stops the peer runtime, flushing local record writes first.
    /// </summary>
    private static void StopClusterRuntime()
    {
        try
        {
            var clusterRuntime = Ioc.Default.GetRequiredService<IClusterRuntime>();
            // Run the shutdown off the UI thread: awaiting on the UI thread would deadlock,
            // because the continuations of StopAsync need the dispatcher that is blocked here
            Task.Run(clusterRuntime.StopAsync).Wait(TimeSpan.FromSeconds(20));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to stop the cluster runtime gracefully");
        }
    }

    /// <summary>
    ///     Saves application settings to the configuration file. Only the leader writes the file,
    ///     because every instance shares it.
    /// </summary>
    private static void SaveAppSettings()
    {
        // The settings file is shared, so only the leader writes it; other instances leave it untouched
        if (!Ioc.Default.GetRequiredService<IClusterLeadership>().IsLeader) return;
        var appSettings = Ioc.Default.GetRequiredService<IAppSettings>();
        var configService = Ioc.Default.GetRequiredService<ISettingsPersistenceService>();
        configService.Save(appSettings);
    }
}