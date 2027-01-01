namespace Witcher3StringEditor.Contracts.ShellIntegration;

/// <summary>
///     Defines a contract for opening a local folder in the operating system's file manager
/// </summary>
public interface IFolderOpenService
{
    /// <summary>
    ///     Opens a local folder with the system's default file manager
    /// </summary>
    /// <param name="folderPath">The full path of the folder to open</param>
    void Open(string folderPath);
}
