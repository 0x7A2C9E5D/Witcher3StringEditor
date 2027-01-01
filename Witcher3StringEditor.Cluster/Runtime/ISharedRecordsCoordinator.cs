using System.Collections.ObjectModel;
using Witcher3StringEditor.Cluster.Records;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.RecentFiles;

namespace Witcher3StringEditor.Cluster.Runtime;

/// <summary>
///     Bridge between the application settings collections and the replicated shared record log.
/// </summary>
public interface ISharedRecordsCoordinator
{
    /// <summary>
    ///     Gets the recent file entries shown in the application.
    /// </summary>
    ObservableCollection<IRecentFileEntry> RecentItems { get; }

    /// <summary>
    ///     Gets the backup entries shown in the application.
    /// </summary>
    ObservableCollection<IBackupItem> BackupItems { get; }

    /// <summary>
    ///     Creates a point-in-time view of the current shared records.
    /// </summary>
    /// <returns>The encoded recent file and backup records</returns>
    SharedRecordsSnapshot CreateCurrentSnapshot();

    /// <summary>
    ///     Registers the publisher that receives local record mutations.
    /// </summary>
    /// <param name="publisher">The publisher to receive local mutations</param>
    void AttachPublisher(ISharedRecordPublisher publisher);

    /// <summary>
    ///     Adds or updates a recent file entry.
    /// </summary>
    /// <param name="filePath">The path of the recently opened file</param>
    /// <param name="openedTime">The time the file was opened</param>
    void UpsertRecentFile(string filePath, DateTime openedTime);

    /// <summary>
    ///     Deletes a recent file entry and replicates its tombstone.
    /// </summary>
    /// <param name="entry">The recent file entry to delete</param>
    void DeleteRecentFile(IRecentFileEntry entry);

    /// <summary>
    ///     Adds or updates a backup entry.
    /// </summary>
    /// <param name="item">The backup item to store</param>
    void UpsertBackup(IBackupItem item);

    /// <summary>
    ///     Deletes a backup entry and replicates its tombstone.
    /// </summary>
    /// <param name="item">The backup item to delete</param>
    void DeleteBackup(IBackupItem item);

    /// <summary>
    ///     Applies a replicated snapshot to the settings collections.
    /// </summary>
    /// <param name="snapshot">The replicated shared records snapshot</param>
    void ApplySnapshot(SharedRecordsSnapshot snapshot);

    /// <summary>
    ///     Marks a replicated mutation as committed.
    /// </summary>
    /// <param name="key">The normalized key of the committed record</param>
    void NotifyUpdateCompleted(string key);

    /// <summary>
    ///     Waits until all pending local mutations have been committed.
    /// </summary>
    /// <param name="timeout">The maximum time to wait</param>
    /// <returns>A task that completes when pending mutations are committed or the timeout elapses</returns>
    Task FlushAsync(TimeSpan timeout);
}