using System.Diagnostics;
using Serilog;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Defines a contract for handing a target to the operating system shell
/// </summary>
internal interface IShellLaunchService
{
    /// <summary>
    ///     Launches the target with its registered application; failures are logged only
    /// </summary>
    /// <param name="target">The full path or URL to hand to the shell</param>
    void Launch(string target);
}

/// <summary>
///     Hands a target to the operating system shell
/// </summary>
internal sealed class ShellLaunchService : IShellLaunchService
{
    /// <summary>
    ///     Launches the target with its registered application; failures are logged only
    /// </summary>
    /// <param name="target">The full path or URL to hand to the shell</param>
    public void Launch(string target)
    {
        try
        {
            // Let the shell open the target with its registered handler and release the process handle
            using var _ = Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true
            });
            Log.Information("Opened external resource: {Target}", target);
        }
        catch (Exception ex)
        {
            // No handler is registered for the target or the path is gone; the click just does
            // nothing in the UI, so the log is the only trace left behind.
            Log.Error(ex, "Failed to open external resource: {Target}", target);
        }
    }
}
