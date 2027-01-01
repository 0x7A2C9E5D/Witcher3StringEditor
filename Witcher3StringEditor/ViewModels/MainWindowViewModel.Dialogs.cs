using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.Input;
using HanumanInstitute.MvvmDialogs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyModel;
using Syncfusion.Data.Extensions;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.Logging;
using Witcher3StringEditor.Contracts.RecentFiles;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.ShellIntegration;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Dialogs.ViewModels;
using Witcher3StringEditor.Glossaries;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Serialization.Serializers;

namespace Witcher3StringEditor.ViewModels;

/// <summary>
///     Dialog commands: each opens one dialog and hands it what it needs. The translation dialog also resolves its
///     own translator, which owns any glossary support, and disposes the translator when the dialog closes.
/// </summary>
internal partial class MainWindowViewModel
{
    /// <summary>
    ///     Shows the backup dialog
    /// </summary>
    [RelayCommand]
    private async Task ShowBackupDialog()
    {
        // Resolve the view model dependencies and show the backup dialog
        await dialogService.ShowDialogAsync(this,
            new BackupDialogViewModel(
                serviceProvider.GetRequiredService<IAppSettings>(),
                serviceProvider.GetRequiredService<IBackupService>(),
                serviceProvider.GetRequiredService<IDialogService>()));
    }

    /// <summary>
    ///     Shows the save dialog
    /// </summary>
    [RelayCommand(CanExecute = nameof(HasW3StringItems))]
    private async Task ShowSaveDialog()
    {
        // Show the save dialog with the loaded items and the current output folder
        await dialogService.ShowDialogAsync(this,
            new SaveDialogViewModel(
                serviceProvider.GetRequiredService<IAppSettings>(),
                serviceProvider.GetRequiredService<IW3StringSerializerCoordinator>(),
                serviceProvider.GetRequiredService<IDialogService>(),
                W3StringItems!,
                OutputFolder));
    }

    /// <summary>
    ///     Shows the log dialog
    /// </summary>
    [RelayCommand]
    private async Task ShowLogDialog()
    {
        using var logDialogViewModel = new LogDialogViewModel(
            serviceProvider.GetRequiredService<ILogAccessService>(),
            serviceProvider.GetRequiredService<ILogCleanupService>(),
            serviceProvider.GetRequiredService<IFolderOpenService>(),
            serviceProvider.GetRequiredService<IAppLinksService>(),
            serviceProvider.GetRequiredService<IDialogService>());
        await dialogService.ShowDialogAsync<LogDialogViewModel>(this, logDialogViewModel); // Show the log dialog
    }

    /// <summary>
    ///     Shows the settings dialog
    /// </summary>
    [RelayCommand]
    private async Task ShowSettingsDialog()
    {
        await dialogService.ShowDialogAsync(this,
            new SettingDialogViewModel(
                serviceProvider.GetRequiredService<IAppSettings>(),
                serviceProvider.GetRequiredService<IDialogService>(),
                translatorProviderService.GetTranslatorNames(),
                serviceProvider.GetRequiredService<ICultureResolver>().SupportedCultures,
                serviceProvider.GetRequiredService<IFileAssociationService>())); // Show the settings dialog
    }

    /// <summary>
    ///     Shows about dialog
    /// </summary>
    [RelayCommand]
    private async Task ShowAbout()
    {
        await dialogService.ShowDialogAsync(this, // Show about dialog
            new AboutDialogViewModel(
                new Dictionary<string, object?> // Create view model with application information
                {
                    { "Version", ThisAssembly.AssemblyInformationalVersion }, // Application version
                    { "BuildTime", BuildInformation.BuildAt.ToLocalTime() }, // Build time
                    {
                        "OS", $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})"
                    }, // OS information
                    { "Runtime", RuntimeInformation.FrameworkDescription }, // Runtime information
                    {
                        "Package", DependencyContext.Default?
                            .RuntimeLibraries.Where(static x => x.Type == "package")
                            .OrderBy(x => x.Name, StringComparer.InvariantCulture)
                    }
                }));
    }

    /// <summary>
    ///     Shows the recent files dialog
    /// </summary>
    [RelayCommand]
    private async Task ShowRecentDialog()
    {
        using var recentDialogViewModel = new RecentDialogViewModel(
            serviceProvider.GetRequiredService<IRecentFilesService>(),
            serviceProvider.GetRequiredService<IDialogService>());
        await dialogService.ShowDialogAsync(this, recentDialogViewModel); // Show the recent files dialog
    }

    /// <summary>
    ///     Determines whether translate dialog can be shown
    /// </summary>
    /// <returns>True if translate dialog can be shown, false otherwise</returns>
    private bool CanShowTranslateDialog()
    {
        return documentStateMachine.Current.CanTranslate; // Delegate to the document state
    }

    /// <summary>
    ///     Shows translation dialog
    /// </summary>
    /// <param name="selectedItem">The initially selected item in the dialog</param>
    [RelayCommand(CanExecute = nameof(CanShowTranslateDialog))]
    private async Task ShowTranslateDialog(IW3StringItem? selectedItem)
    {
        var itemsToUse = PagedSource ?? W3StringItems!; // Use filtered items if available
        // The translator is transient: the instance handed to the dialog is the one that has to be
        // released, so it is kept here and disposed instead of being resolved a second time.
        var translator = translatorProviderService.GetTranslator(AppSettings.Translator);
        var translationDialogViewModel = new TranslationDialogViewModel(
            serviceProvider.GetRequiredService<IAppSettings>(),
            translator,
            [.. itemsToUse],
            selectedItem is not null ? itemsToUse.IndexOf(selectedItem) : 0,
            serviceProvider.GetRequiredService<IDialogService>());
        try
        {
            await dialogService.ShowDialogAsync(this, translationDialogViewModel); // Show translation dialog
        }
        finally
        {
            // The translator is transient and may hold a client that has to be released even when the
            // dialog fails to show.
            if (translator is IDisposable disposable)
                disposable.Dispose();
        }
    }

    /// <summary>
    ///     Shows the glossary dialog
    /// </summary>
    [RelayCommand]
    private async Task ShowGlossaryDialog()
    {
        await glossaryManager.InitializeAsync(); // Wait for the directory before the list is shown
        await dialogService.ShowDialogAsync(this,
            new GlossaryManagerDialogViewModel(
                serviceProvider.GetRequiredService<IGlossaryManager>(),
                serviceProvider.GetRequiredService<IGlossaryProvider>(),
                serviceProvider.GetRequiredService<IDialogService>())); // Show the glossary dialog
    }
}