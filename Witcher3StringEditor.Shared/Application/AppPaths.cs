using System.IO;

namespace Witcher3StringEditor.Shared.Application;

/// <summary>
///     A class that provides helper methods for working with paths.
/// </summary>
public static class AppPaths
{
    /// <summary>
    ///     The application data directory.
    /// </summary>
    public static readonly string AppDataDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            DebugHelper.IsDebug ? "Witcher3StringEditor_Debug" : "Witcher3StringEditor");

    /// <summary>
    ///     The application settings path.
    /// </summary>
    public static readonly string ConfigPath = Path.Combine(AppDataDirectory, "AppSettings.json");

    /// <summary>
    ///     The log directory.
    /// </summary>
    public static readonly string LogDirectory = Path.Combine(AppDataDirectory, "Logs");

    /// <summary>
    ///     The backup directory.
    /// </summary>
    public static readonly string BackupDirectory = Path.Combine(AppDataDirectory, "Backup");

    /// <summary>
    ///     The dictionary directory.
    /// </summary>
    public static readonly string DictionaryDirectory = Path.Combine(AppDataDirectory, "Dictionaries");

    /// <summary>
    ///     Directory holding metadata-only records of running instances for cluster discovery.
    /// </summary>
    public static readonly string ClusterRegistryDirectory = Path.Combine(AppDataDirectory, "Cluster");
}