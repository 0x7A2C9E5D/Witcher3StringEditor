using System.Text.Json;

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
