using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Serilog;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.RecentFiles;
using Witcher3StringEditor.Models;
using Witcher3StringEditor.Services.JsonConverters;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Defines a contract for configuration file saving and loading operations
///     Provides methods to save and load settings to and from configuration files
/// </summary>
internal interface ISettingsPersistenceService
{
    /// <summary>
    ///     Saves the specified settings to a configuration file. Callers that share the file
    ///     between instances must only invoke this on the leader.
    /// </summary>
    /// <typeparam name="T">The type of settings to save</typeparam>
    /// <param name="settings">The settings to save</param>
    /// <remarks>
    ///     The runtime type of the settings decides what is written, so an instance reached through an
    ///     interface still persists the properties of the model behind it
    /// </remarks>
    public void Save<T>(T settings);

    /// <summary>
    ///     Loads settings from a configuration file
    /// </summary>
    /// <typeparam name="T">The type of settings to load</typeparam>
    /// <returns>The loaded settings, or a new instance when the file does not exist yet</returns>
    /// <exception cref="IOException">Thrown when the file cannot be read</exception>
    /// <exception cref="JsonException">Thrown when the file does not hold valid settings</exception>
    public T Load<T>() where T : new();
}

/// <summary>
///     Reads and writes the application settings file
/// </summary>
/// <remarks>
///     A save never writes the file in place: the JSON is written to a temporary file that then replaces
///     the target in one move, so another instance reading the file sees the previous settings or the new
///     ones, never a half-written file. The writes themselves are serialized across processes, because
///     every running instance shares the same settings file
/// </remarks>
internal class SettingsPersistenceService : ISettingsPersistenceService
{
    /// <summary>
    ///     How many times one write is tried before it is given up on
    /// </summary>
    private const int SaveAttempts = 3;

    /// <summary>
    ///     Serializes every instance that saves the settings file, so a leader handover can never
    ///     interleave two writes on the same file.
    /// </summary>
    /// <remarks>
    ///     The debug build gets a lock of its own: a debug instance and a release instance keep their
    ///     settings in different folders, so they never contend for the same file.
    /// </remarks>
    private static readonly string mutexName = DebugHelper.IsDebug
        ? "Witcher3StringEditor_SettingsFile_Debug"
        : "Witcher3StringEditor_SettingsFile";

    /// <summary>
    ///     The settings file this service reads and writes
    /// </summary>
    private readonly string filePath;

    /// <summary>
    ///     The serializer settings both directions share, so a value written here can be read back
    /// </summary>
    /// <remarks>
    ///     The converters are what make the model survive a round trip: the interface-typed collections
    ///     are written as their concrete items, and an encoding or a language is written as the text the
    ///     game and the user interface actually name it by
    /// </remarks>
    private readonly JsonSerializerOptions jsonSerializerOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new EncodingJsonConverter(),
            new LanguageJsonConverter(),
            new InterfaceJsonConverter<IRecentFileEntry, RecentItem>(),
            new InterfaceJsonConverter<IBackupItem, BackupItem>(),
            new ObservableCollectionJsonConverter<IBackupItem>(),
            new ObservableCollectionJsonConverter<IRecentFileEntry>()
        }
    };

    /// <summary>
    ///     Initializes a new instance of the SettingsPersistenceService class for the given settings file
    /// </summary>
    /// <param name="filePath">The path to the configuration file</param>
    /// <remarks>
    ///     The folder holding the file is created here, so the first save of a fresh profile has a
    ///     directory to write into
    /// </remarks>
    public SettingsPersistenceService(string filePath)
    {
        // Store the target file and make sure its folder exists
        this.filePath = filePath;
        var configDirectory = Directory.GetParent(filePath)!.FullName;
        Directory.CreateDirectory(configDirectory);
    }

    /// <summary>
    ///     Initializes a new instance of the SettingsPersistenceService class for the settings file of
    ///     this application
    /// </summary>
    public SettingsPersistenceService() : this(AppPaths.ConfigPath)
    {
        // The application settings file path is passed to the other constructor
    }

    /// <summary>
    ///     Saves the specified settings to a configuration file.
    ///     The file is replaced atomically so concurrent instances never read a partially written file,
    ///     and to write itself is serialized across processes.
    /// </summary>
    /// <typeparam name="T">The type of settings to save</typeparam>
    /// <param name="settings">The settings to save</param>
    /// <remarks>
    ///     A save that cannot take the file lock gives up instead of waiting: the settings are written
    ///     again by the next save or by the exit of the application, so missing this one costs nothing
    ///     but the values of this moment
    /// </remarks>
    public void Save<T>(T settings)
    {
        // Serialize the runtime type, not the type the caller was holding: callers pass the settings
        // through IAppSettings, and the interface carries neither the persisted property names nor
        // the ignored ones — all of that lives on the model. Serializing the interface would write
        // names that Load<AppSettings> cannot read back, which silently reset those settings on the
        // next start.
        var json = JsonSerializer.Serialize(settings, settings!.GetType(), jsonSerializerOptions);
        using var mutex = new Mutex(false, mutexName);
        var acquired = false;
        try
        {
            try
            {
                acquired = mutex.WaitOne(TimeSpan.FromSeconds(3));
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (!acquired)
            {
                Log.Warning("Timed out waiting for the application settings file lock");
                return;
            }

            WriteAtomically(json);
        }
        finally
        {
            if (acquired) mutex.ReleaseMutex();
        }
    }

    /// <summary>
    ///     Loads settings from a configuration file
    /// </summary>
    /// <typeparam name="T">The type of settings to load</typeparam>
    /// <returns>The loaded settings, or a new instance if the file does not exist</returns>
    /// <remarks>
    ///     A file that exists but cannot be read is not turned into defaults here: the exception is left to
    ///     the caller, and the start reports the broken file instead of carrying on with values the user
    ///     never chose
    /// </remarks>
    /// <exception cref="IOException">Thrown when the file cannot be read</exception>
    /// <exception cref="JsonException">Thrown when the file does not hold valid settings</exception>
    public T Load<T>() where T : new()
    {
        if (!File.Exists(filePath)) // Check if config file exists
            return new T(); // Create new instance if file doesn't exist

        var content = File.ReadAllText(filePath); // Read file content
        var result = JsonSerializer.Deserialize<T>(content, jsonSerializerOptions); // Deserialize content
        return result ?? new T(); // Return deserialized object or new instance if null
    }

    /// <summary>
    ///     Writes the settings, replacing the file in one move
    /// </summary>
    /// <param name="json">The serialized settings to write</param>
    /// <remarks>
    ///     The content is written to a temporary file of this process first and then moved over the
    ///     target, so the target is never seen half written. A move can fail while another process
    ///     holds the file, so it is tried a few times with a short pause between the attempts; one write
    ///     that keeps failing is logged and dropped, because the settings are saved again on the next
    ///     change or on exit
    /// </remarks>
    private void WriteAtomically(string json)
    {
        // Write to a temporary file first and move it over the target so the target is never partial
        var temporary = $"{filePath}.{Environment.ProcessId}.tmp";
        for (var attempt = 1; attempt <= SaveAttempts; attempt++)
            try
            {
                File.WriteAllText(temporary, json);
                File.Move(temporary, filePath, true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == SaveAttempts)
                {
                    Log.Warning(ex, "Failed to save the application settings");
                    return;
                }

                Thread.Sleep(50 * attempt);
            }
    }
}