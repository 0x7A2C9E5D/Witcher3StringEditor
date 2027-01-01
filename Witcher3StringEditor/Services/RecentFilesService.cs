using System.Collections.ObjectModel;
using Serilog;
using Witcher3StringEditor.Cluster.Runtime;
using Witcher3StringEditor.Contracts.RecentFiles;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Provides access to the recent files, backed by the replicated shared records state.
/// </summary>
/// <param name="sharedRecords">Shared records bridge.</param>
internal class RecentFilesService(ISharedRecordsCoordinator sharedRecords) : IRecentFilesService
{
    /// <summary>
    ///     Gets the collection of recent files.
    /// </summary>
    public ObservableCollection<IRecentFileEntry> RecentItems =>
        sharedRecords.RecentItems; // The collection is owned by the shared records state

    /// <summary>
    ///     Adds or updates the specified file path in the recent files list.
    /// </summary>
    public void AddOrUpdateRecentFile(string filePath)
    {
        // Ignore empty paths so a broken entry is never recorded
        if (string.IsNullOrWhiteSpace(filePath))
        {
            Log.Warning("Attempted to add empty file path to recent files");
            return;
        }

        // Record the path with the current timestamp
        sharedRecords.UpsertRecentFile(filePath, DateTime.Now);
    }

    /// <summary>
    ///     Removes the specified file path from the recent files list.
    /// </summary>
    public void RemoveRecentFile(IRecentFileEntry recentFileEntry)
    {
        // Delete the entry from the shared records and log the change
        sharedRecords.DeleteRecentFile(recentFileEntry);
        Log.Information("Removed a recent file entry");
    }
}