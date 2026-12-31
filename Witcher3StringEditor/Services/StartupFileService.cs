using System.IO;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using Witcher3StringEditor.Shared.Messaging;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Defines a contract for handling the file a launch was asked to open.
///     Resolves the file passed on the command line (for example through "Open with")
///     and requests the application to open it.
/// </summary>
public interface IStartupFileService
{
    /// <summary>
    ///     Gets the supported file path passed on the command line.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The first existing argument with a supported extension, or null when there is none.</returns>
    string? GetStartupFile(string[] args);

    /// <summary>
    ///     Requests the main window to open the specified file.
    /// </summary>
    /// <param name="filePath">The path of the file to open.</param>
    void OpenFile(string filePath);
}

/// <summary>
///     Handles the file a launch was asked to open (for example through "Open with").
///     Resolves the supported file passed on the command line and requests the application to open it.
/// </summary>
internal sealed class StartupFileService : IStartupFileService
{
    // The file extensions a command-line path may carry (for example through "Open with")
    private static readonly string[] SupportedExtensions = [".csv", ".w3strings", ".xlsx"];

    /// <summary>
    ///     Gets the supported file path passed on the command line.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>
    ///     The first existing argument with a supported extension, or null if none is found.
    /// </returns>
    public string? GetStartupFile(string[] args)
    {
        // Pick the first argument that exists and has a supported file extension
        return args.FirstOrDefault(arg =>
            SupportedExtensions.Contains(Path.GetExtension(arg), StringComparer.OrdinalIgnoreCase) &&
            File.Exists(arg));
    }

    /// <summary>
    ///     Requests the main window to open the specified file.
    /// </summary>
    /// <param name="filePath">The file path to open.</param>
    public void OpenFile(string filePath)
    {
        // Opening a file is a notification: the main window owns the load and reports its own failures
        WeakReferenceMessenger.Default.Send(new ValueChangedMessage<string>(filePath),
            MessageTokens.RecentFileOpened);
    }
}