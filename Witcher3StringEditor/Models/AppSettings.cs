using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.RecentFiles;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Contracts.W3Strings;

namespace Witcher3StringEditor.Models;

/// <summary>
///     Represents the application settings model
///     Implements the IAppSettings interface and provides observable properties for data binding
///     This class is used to store and manage application-level settings and preferences
/// </summary>
internal partial class AppSettings : ObservableObject, IAppSettings
{
    /// <summary>
    ///     Initializes a new instance of the AppSettings class
    ///     Creates an empty settings object with default values
    /// </summary>
    public AppSettings()
    {
        // Nothing to assign: every property keeps the default value declared with it
    }

    /// <summary>
    ///     Initializes a new instance of the AppSettings class with specified values
    ///     This constructor is used during JSON deserialization
    /// </summary>
    /// <param name="gameExePath">The path to the game executable</param>
    /// <param name="preferredW3StringFileType">The preferred The Witcher 3 file format</param>
    /// <param name="preferredW3Language">The preferred language</param>
    /// <param name="backupItems">The collection of backup items, may be null when the settings file lacks it</param>
    /// <param name="recentItems">The collection of recent items, may be null when the settings file lacks it</param>
    [JsonConstructor]
    public AppSettings(string gameExePath, W3StringFileFormat preferredW3StringFileType,
        W3Language? preferredW3Language, ObservableCollection<IBackupItem>? backupItems,
        ObservableCollection<IRecentFileEntry>? recentItems)
    {
        GameExePath = gameExePath;
        // A settings file written by an older version may lack either collection, so null becomes empty
        BackupItems = backupItems is null ? [] : [.. backupItems];
        RecentItems = recentItems is null ? [] : [.. recentItems];
        PreferredW3StringFileType = preferredW3StringFileType;
        PreferredW3Language = preferredW3Language ?? DefaultPreferredW3Language; // Settings may predate the language
    }

    /// <summary>
    ///     The language the settings start from when they carry none: the user's display language, then the
    ///     one the machine was installed in, and English when the language table holds no language for either
    /// </summary>
    /// <remarks>
    ///     Following the display language keeps a first run from offering to translate into a language its
    ///     user may not read, and it differs from the installation language on a machine whose display
    ///     language was changed after install. The table decides what counts as a match, so a machine in a
    ///     language no container is written for falls back to English
    /// </remarks>
    private static W3Language DefaultPreferredW3Language =>
        W3Language.FromCulture(CultureInfo.CurrentUICulture)
        ?? W3Language.FromCulture(CultureInfo.InstalledUICulture)
        ?? W3Language.Default; // First match wins; W3Language.Default is the English fallback

    /// <summary>
    ///     Gets or sets the path to the game executable
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    public partial string GameExePath { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the application language
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    public partial string Language { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the page size for pagination
    /// </summary>
    [ObservableProperty]
    public partial int PageSize { get; set; } = 30;

    /// <summary>
    ///     Gets or sets the preferred language for The Witcher 3 string operations
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    /// <remarks>
    ///     Persisted under the name the property had before it was renamed, so existing settings files keep their value
    /// </remarks>
    [ObservableProperty]
    [JsonPropertyName("PreferredLanguage")]
    public partial W3Language PreferredW3Language { get; set; } = DefaultPreferredW3Language;

    /// <summary>
    ///     Gets or sets the preferred payload encoding written for .w3strings files
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    public partial Encoding PreferredW3StringsEncoding { get; set; } = Encoding.Unicode;

    /// <summary>
    ///     Gets or sets the preferred The Witcher 3 file format for operations
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    /// <remarks>
    ///     Persisted under the name the property had before it was renamed, so existing settings files keep their value
    /// </remarks>
    [ObservableProperty]
    [JsonPropertyName("PreferredFileType")]
    public partial W3StringFileFormat PreferredW3StringFileType { get; set; }

    /// <summary>
    ///     Gets or sets the preferred translator service
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    public partial string Translator { get; set; } = "MicrosoftTranslator";

    /// <summary>
    ///     Gets the URL to the NexusMods page for this application
    ///     This property is ignored during JSON serialization
    /// </summary>
    [JsonIgnore]
    public string NexusModsUrl =>
        "https://www.nexusmods.com/witcher3/mods/10032"; // Fixed link to the mod page, not a setting

    /// <summary>
    ///     Gets the collection of recently opened items
    ///     This collection supports data binding through the ObservableObject base class
    /// </summary>
    public ObservableCollection<IRecentFileEntry> RecentItems { get; } = [];

    /// <summary>
    ///     Gets the collection of backup items
    ///     This collection supports data binding through the ObservableObject base class
    /// </summary>
    public ObservableCollection<IBackupItem> BackupItems { get; } = [];
}