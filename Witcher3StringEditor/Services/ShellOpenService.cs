using System.Diagnostics;
using Witcher3StringEditor.Contracts.ShellIntegration;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Provides functionality to open paths in Windows Explorer
///     Implements the IShellOpenService interface to handle opening file system paths
/// </summary>
internal class ShellOpenService : IShellOpenService
{
    /// <summary>
    ///     Opens the specified path in Windows Explorer
    /// </summary>
    /// <param name="path">The path to open in Windows Explorer</param>
    public void Open(string path)
    {
        using var _ = Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
    }
}