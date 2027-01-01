using System.IO;
using Serilog;
using Witcher3StringEditor.Contracts.Logging;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Removes old log files from the log directory
/// </summary>
internal sealed class LogCleanupService : ILogCleanupService
{
    /// <summary>
    ///     Deletes all log files except the most recently written one
    /// </summary>
    public void Cleanup()
    {
        var files = Directory.GetFiles(AppPaths.LogDirectory);
        if (files.Length <= 1)
        {
            Log.Information("No log cleanup needed: at most one log file exists");
            return;
        }

        var deletedCount = 0;
        foreach (var file in files.OrderByDescending(File.GetLastWriteTime).Skip(1))
            try
            {
                File.Delete(file);
                deletedCount++;
                Log.Information("Deleted log file: {Path}", file);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to delete log file: {Path}", file);
            }

        Log.Information("Deleted {Count} log files", deletedCount);
    }
}
