using System.Runtime.InteropServices;
using Serilog;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Provides application diagnostics functionality
/// </summary>
internal interface IAppDiagnosticsService
{
    /// <summary>
    ///     Logs information about the application startup
    /// </summary>
    void LogStartupInfo();
}

/// <summary>
///     Provides application diagnostics functionality
/// </summary>
/// <param name="appSettings">The application settings providing the selected language.</param>
/// <param name="cultureResolver">The resolver providing the supported cultures.</param>
internal class AppDiagnosticsService(
    IAppSettings appSettings,
    ICultureResolver cultureResolver)
    : IAppDiagnosticsService
{
    /// <summary>
    ///     Logs information about the application startup
    /// </summary>
    public void LogStartupInfo()
    {
        // Log application, environment and localization details in turn
        LogApplicationInfo();
        LogEnvironmentInfo();
        LogLocalizationInfo();
    }

    /// <summary>
    ///     Logs information about the application
    /// </summary>
    private static void LogApplicationInfo()
    {
        // Record the application version and whether this is a debug build
        Log.Information("Application started");
        Log.Information("Application Version: {Version}", ThisAssembly.AssemblyFileVersion);
        Log.Information("Is Debug: {IsDebug}", DebugHelper.IsDebug);
    }

    /// <summary>
    ///     Logs information about the environment
    /// </summary>
    private static void LogEnvironmentInfo()
    {
        // Record the operating system, runtime, working directory and AppData location
        Log.Information("OS Version: {Version}",
            $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        Log.Information(".Net Runtime: {Runtime}", RuntimeInformation.FrameworkDescription);
        Log.Information("Current Directory: {Directory}", Environment.CurrentDirectory);
        Log.Information("AppData Folder: {Folder}", AppPaths.AppDataDirectory);
    }

    /// <summary>
    ///     Logs information about the localization
    /// </summary>
    private void LogLocalizationInfo()
    {
        // Record the installed language packs and the currently selected language
        var supportedCultures = cultureResolver.SupportedCultures;
        Log.Information("Installed W3Language Packs: {Languages}",
            string.Join(", ", supportedCultures.Select(x => x.Name)));
        Log.Information("Current W3Language: {W3Language}", appSettings.Language);
    }
}