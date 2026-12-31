using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using HanumanInstitute.MvvmDialogs;
using Serilog;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Shared.Extensions;
using Witcher3StringEditor.Shared.Messaging;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Provides settings management functionality
///     Implements the ISettingsManagerService interface to handle checking and applying application settings
/// </summary>
internal class SettingsManagerService : ISettingsManagerService
{
    private readonly IDialogService dialogService;

    /// <summary>
    ///     Initializes a new instance of the SettingsManagerService class
    /// </summary>
    /// <param name="appSettings">The application settings instance</param>
    /// <param name="dialogService">The dialog service used to inform the user about invalid settings</param>
    public SettingsManagerService(IAppSettings appSettings, IDialogService dialogService)
    {
        AppSettings = appSettings; // Store the app settings instance
        this.dialogService = dialogService; // Store the dialog service
        if (AppSettings is INotifyPropertyChanged
            notifyPropertyChanged) // Check if app settings supports property change notifications
            notifyPropertyChanged.PropertyChanged += OnAppSettingsPropertyChanged; // Register property change handler
    }

    /// <summary>
    ///     Gets the application settings this service watches.
    /// </summary>
    public IAppSettings AppSettings { get; }

    /// <summary>
    ///     Checks the current application settings and logs information about them
    ///     A path that is set but missing is reported to the user; an unset path is not an error,
    ///     because the game can be configured later from the settings
    /// </summary>
    /// <param name="dialogOwner">The window that owns the message box shown for invalid settings.</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task CheckSettings(INotifyPropertyChanged dialogOwner)
    {
        var hasErrors = !ValidateGameExePath(AppSettings); // Validate game executable path
        LogAdditionalSettings(AppSettings); // Log additional settings
        await HandleValidationResult(dialogOwner, hasErrors); // Handle validation result
    }

    /// <summary>
    ///     Validates the game executable path setting
    /// </summary>
    /// <param name="appSettings">The application settings instance</param>
    /// <returns>
    ///     <c>false</c> when a path is set but the file is missing; <c>true</c> when the path is unset
    ///     or points at an existing file.
    /// </returns>
    private static bool ValidateGameExePath(IAppSettings appSettings)
    {
        if (!string.IsNullOrWhiteSpace(appSettings.GameExePath)) // Check if game executable path is set
        {
            if (!File.Exists(appSettings.GameExePath)) // Check if game executable exists
            {
                Log.Error("The game executable path is invalid: {Path}",
                    appSettings.GameExePath); // Log game executable path invalid message
                return false; // Return false if game executable does not exist
            }

            Log.Information("The game executable path has been set to {Path}",
                appSettings.GameExePath); // Log valid game executable path message
            return true; // Return true if game executable exists
        }

        Log.Warning("The game executable path is unset"); // Log game executable path unset message
        return true; // Return true if game executable path is unset
    }

    /// <summary>
    ///     Logs additional settings
    /// </summary>
    /// <param name="appSettings">The application settings instance</param>
    private static void LogAdditionalSettings(IAppSettings appSettings)
    {
        Log.Information(
            "Current settings -> Preferred filetype: {Filetype}, Preferred language: {W3Language}, Preferred W3Strings encoding: {Encoding}, Translator: {Translator}",
            appSettings.PreferredW3StringFileType, appSettings.PreferredW3Language,
            appSettings.PreferredW3StringsEncoding.WebName,
            appSettings.Translator); // Log the relevant settings in a single entry
    }

    /// <summary>
    ///     Handles the result of settings validation
    /// </summary>
    /// <param name="dialogOwner">The window that owns the message box.</param>
    /// <param name="hasErrors">Whether validation found errors</param>
    private async Task HandleValidationResult(INotifyPropertyChanged dialogOwner, bool hasErrors)
    {
        if (hasErrors) // If there are errors
            await dialogService.MessageBoxNotifyAsync(dialogOwner, Strings.PathInvalidMessage,
                Strings.PathInvalidCaption, MessageBoxIcon.Error); // Tell the user that a path is invalid
        else
            Log.Information("Settings are correct"); // Log settings correct message
    }

    /// <summary>
    ///     Handles the PropertyChanged event of the AppSettings object
    ///     Sends messages based on which property changed
    /// </summary>
    /// <param name="sender">The source of the event</param>
    /// <param name="e">A PropertyChangedEventArgs that contains the event data</param>
    private void OnAppSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Handle different property changes with appropriate actions
        switch (e.PropertyName) // Switch on property name
        {
            case nameof(IAppSettings.GameExePath): // If GameExePath changed
                _ = WeakReferenceMessenger.Default.Send(new ValueChangedMessage<bool>(true), // Send message
                    MessageTokens.GameExePathChanged);
                break;
            case nameof(IAppSettings.Translator): // If Translator changed
                ApplyTranslatorChange(AppSettings); // Apply translator change
                break;
            case nameof(IAppSettings.Language): // If W3Language changed
                ApplyLanguageChange(AppSettings.Language); // Apply language change
                break;
            case nameof(IAppSettings.PageSize): // If PageSize changed
                _ = WeakReferenceMessenger.Default.Send(
                    new ValueChangedMessage<int>(((IAppSettings)sender!).PageSize), // Send message
                    MessageTokens.PageSizeChanged);
                break;
        }
    }

    /// <summary>
    ///     Applies the translator change and logs the new translator
    /// </summary>
    /// <param name="appSettings">The application settings instance</param>
    private static void ApplyTranslatorChange(IAppSettings appSettings)
    {
        // Log the change and notify listeners through the messenger
        Log.Information("Translator changed to {Translator}", appSettings.Translator);
        _ = WeakReferenceMessenger.Default.Send(new ValueChangedMessage<string>(appSettings.Translator),
            MessageTokens.TranslatorChanged); // Send message
    }

    /// <summary>
    ///     Applies the language change and updates the culture
    /// </summary>
    /// <param name="language">The new language code</param>
    private static void ApplyLanguageChange(string language)
    {
        try
        {
            I18NExtension.Culture = new CultureInfo(language); // Set the new culture
            Log.Information("W3Language changed to {W3Language}", language); // Log successful language change
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to change language"); // Log any errors during language change
        }
    }
}