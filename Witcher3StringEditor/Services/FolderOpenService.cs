using Witcher3StringEditor.Contracts.ShellIntegration;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Opens a local folder in the operating system's file manager
/// </summary>
internal sealed class FolderOpenService(IShellLaunchService shellLaunchService) : IFolderOpenService
{
    /// <summary>
    ///     Opens a local folder with the system's default file manager
    /// </summary>
    /// <param name="folderPath">The full path of the folder to open</param>
    public void Open(string folderPath)
    {
        shellLaunchService.Launch(folderPath);
    }
}
