using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using Serilog;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.RecentFiles;
using Witcher3StringEditor.Contracts.Settings;
using Witcher3StringEditor.Models;
using Witcher3StringEditor.Services;

namespace Witcher3StringEditor.Cluster;

/// <summary>
///     Bridge between the application settings collections and the replicated shared record log.
/// </summary>
internal interface ISharedRecordsCoordinator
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

/// <summary>
///     Main-thread facade over the settings collections. Local writes update the collections
///     immediately and are handed to the publisher; replicated snapshots are materialized
///     idempotently on the UI thread.
/// </summary>
/// <param name="appSettings">The application settings that own the visible collections</param>
/// <param name="settingsPersistence">The service that persists the settings file</param>
/// <param name="leadership">The process-wide leadership state</param>
internal sealed class SharedRecordsCoordinator(
    IAppSettings appSettings,
    ISettingsPersistenceService settingsPersistence,
    IClusterLeadership leadership)
    : ISharedRecordsCoordinator
{
    private static readonly TimeSpan SaveDebounce = TimeSpan.FromSeconds(2);
    private readonly Lock flushLock = new();
    private readonly HashSet<string> pendingKeys = new(StringComparer.Ordinal);
    private TaskCompletionSource<bool>? flushCompletion;
    private string? lastSavedSignature;
    private int pendingWrites;
    private ISharedRecordPublisher? recordPublisher;
    private CancellationTokenSource? saveDebounceSource;

    /// <summary>
    ///     Gets the recent file entries shown in the application.
    /// </summary>
    public ObservableCollection<IRecentFileEntry> RecentItems => appSettings.RecentItems;

    /// <summary>
    ///     Gets the backup entries shown in the application.
    /// </summary>
    public ObservableCollection<IBackupItem> BackupItems => appSettings.BackupItems;

    /// <summary>
    ///     Registers the publisher that receives local record mutations.
    /// </summary>
    /// <param name="publisher">The publisher to receive local mutations</param>
    public void AttachPublisher(ISharedRecordPublisher publisher)
    {
        Volatile.Write(ref recordPublisher, publisher);
    }

    /// <summary>
    ///     Creates a point-in-time view of the current shared records.
    /// </summary>
    /// <returns>The encoded recent file and backup records</returns>
    public SharedRecordsSnapshot CreateCurrentSnapshot()
    {
        var recent = new Dictionary<string, string>(StringComparer.Ordinal);
        var backups = new Dictionary<string, string>(StringComparer.Ordinal);
        InvokeOnUiThread(() =>
        {
            foreach (var item in RecentItems)
                recent[SharedRecordCodec.RecentKey(item.FilePath)] =
                    SharedRecordCodec.EncodeRecent(item);
            foreach (var item in BackupItems)
                backups[SharedRecordCodec.BackupKey(item)] =
                    SharedRecordCodec.EncodeBackup(item);
        });
        return new SharedRecordsSnapshot(recent, backups);
    }

    /// <summary>
    ///     Adds or updates a recent file entry.
    /// </summary>
    /// <param name="filePath">The path of the recently opened file</param>
    /// <param name="openedTime">The time the file was opened</param>
    public void UpsertRecentFile(string filePath, DateTime openedTime)
    {
        var value = string.Empty;
        InvokeOnUiThread(() =>
        {
            var existing = RecentItems.FirstOrDefault(x =>
                string.Equals(x.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                existing.OpenedTime = openedTime;
                value = SharedRecordCodec.EncodeRecent(existing);
            }
            else
            {
                var item = new RecentItem(filePath, openedTime);
                RecentItems.Add(item);
                value = SharedRecordCodec.EncodeRecent(item);
            }
        });
        Publish(new SharedRecordCommand(
            SharedRecordCodec.RecentKey(filePath), value, false));
        ScheduleSave();
    }

    /// <summary>
    ///     Deletes a recent file entry and replicates its tombstone.
    /// </summary>
    /// <param name="entry">The recent file entry to delete</param>
    public void DeleteRecentFile(IRecentFileEntry entry)
    {
        InvokeOnUiThread(() => RecentItems.Remove(entry));
        Publish(new SharedRecordCommand(
            SharedRecordCodec.RecentKey(entry.FilePath),
            SharedRecordCodec.EncodeDeletedRecent(entry.FilePath), false));
        ScheduleSave();
    }

    /// <summary>
    ///     Adds or updates a backup entry.
    /// </summary>
    /// <param name="item">The backup item to store</param>
    public void UpsertBackup(IBackupItem item)
    {
        InvokeOnUiThread(() =>
        {
            var existing = BackupItems.FirstOrDefault(x =>
                HasSameIdentity(x, item.Hash, item.OrginPath));
            if (existing is not null)
            {
                var index = BackupItems.IndexOf(existing);
                BackupItems[index] = item;
            }
            else
            {
                BackupItems.Add(item);
            }
        });
        Publish(new SharedRecordCommand(
            SharedRecordCodec.BackupKey(item),
            SharedRecordCodec.EncodeBackup(item), true));
        ScheduleSave();
    }

    /// <summary>
    ///     Deletes a backup entry and replicates its tombstone.
    /// </summary>
    /// <param name="item">The backup item to delete</param>
    public void DeleteBackup(IBackupItem item)
    {
        InvokeOnUiThread(() =>
        {
            var existing = BackupItems.FirstOrDefault(x =>
                HasSameIdentity(x, item.Hash, item.OrginPath));
            if (existing is not null) BackupItems.Remove(existing);
        });
        Publish(new SharedRecordCommand(
            SharedRecordCodec.BackupKey(item),
            SharedRecordCodec.EncodeDeletedBackup(item), true));
        ScheduleSave();
    }

    /// <summary>
    ///     Materializes the replicated state on the UI thread. Keys with a local write that has
    ///     not reached the log yet are kept, because the snapshot may still be one step behind.
    /// </summary>
    /// <param name="snapshot">The replicated shared records snapshot</param>
    public void ApplySnapshot(SharedRecordsSnapshot snapshot)
    {
        InvokeOnUiThread(() =>
        {
            MaterializeRecent(snapshot.RecentFiles);
            MaterializeBackups(snapshot.Backups);
        });
        ScheduleSave();
    }

    /// <summary>
    ///     Marks a replicated mutation as committed.
    /// </summary>
    /// <param name="key">The normalized key of the committed record</param>
    public void NotifyUpdateCompleted(string key)
    {
        lock (pendingKeys)
        {
            if (!pendingKeys.Remove(key)) return;
        }

        var remaining = Interlocked.Decrement(ref pendingWrites);
        switch (remaining)
        {
            case < 0:
                Interlocked.Exchange(ref pendingWrites, 0);
                return;
            case > 0:
                return;
        }

        lock (flushLock)
        {
            flushCompletion?.TrySetResult(true);
        }
    }

    /// <summary>
    ///     Waits until all pending local mutations have been committed.
    /// </summary>
    /// <param name="timeout">The maximum time to wait</param>
    /// <returns>A task that completes when pending mutations are committed or the timeout elapses</returns>
    public Task FlushAsync(TimeSpan timeout)
    {
        if (Volatile.Read(ref pendingWrites) <= 0) return Task.CompletedTask;
        TaskCompletionSource<bool> completion;
        lock (flushLock)
        {
            if (pendingWrites <= 0) return Task.CompletedTask;
            flushCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            completion = flushCompletion;
        }

        return completion.Task.WaitAsync(timeout, CancellationToken.None);
    }

    /// <summary>
    ///     Applies one replicated recent file. A key that is missing from the snapshot is left
    ///     untouched: the replicated state keeps tombstones forever, so an absent key means this
    ///     instance simply has not received it yet, not that the record was deleted.
    /// </summary>
    /// <param name="snapshot">The encoded recent file records from the replicated snapshot</param>
    private void MaterializeRecent(IReadOnlyDictionary<string, string> snapshot)
    {
        foreach (var pair in snapshot)
        {
            var payload = SharedRecordCodec.DecodeRecent(pair.Value);
            if (payload is null) continue;

            var existing = RecentItems.FirstOrDefault(x =>
                string.Equals(SharedRecordCodec.RecentKey(x.FilePath), pair.Key, StringComparison.Ordinal));
            if (payload.IsDeleted)
            {
                if (existing is not null) RecentItems.Remove(existing);
                continue;
            }

            if (existing is null)
            {
                RecentItems.Add(new RecentItem(payload.FilePath, payload.OpenedTime, payload.IsMarked));
                continue;
            }

            // Keep a newer local value that has not reached the log yet.
            var incoming = SharedRecordCodec.GetVersion(false, pair.Value);
            var current = SharedRecordCodec.GetVersion(false, SharedRecordCodec.EncodeRecent(existing));
            if (!incoming.Supersedes(current)) continue;

            existing.OpenedTime = payload.OpenedTime;
            existing.IsMarked = payload.IsMarked;
        }
    }

    /// <summary>
    ///     Applies the replicated backup records to the visible backup collection.
    /// </summary>
    /// <param name="snapshot">The encoded backup records from the replicated snapshot</param>
    /// <remarks>
    ///     Deletions are applied before the live records and their identities are remembered: a record
    ///     written by a previous version under the old key format must not come back after the deletion
    ///     that replaced it.
    /// </remarks>
    private void MaterializeBackups(IReadOnlyDictionary<string, string> snapshot)
    {
        var records = new List<(string Key, string Value, BackupPayload Payload)>();
        var deleted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var pair in snapshot)
        {
            var payload = SharedRecordCodec.DecodeBackup(pair.Value);
            if (payload is null) continue;

            if (!payload.IsDeleted)
            {
                records.Add((pair.Key, pair.Value, payload));
                continue;
            }

            deleted.Add(IdentityOf(payload.Hash, payload.OriginPath));
            var existing = FindBackup(pair.Key, payload);
            if (existing is not null) BackupItems.Remove(existing);
        }

        foreach (var (key, value, payload) in records)
        {
            if (deleted.Contains(IdentityOf(payload.Hash, payload.OriginPath))) continue;

            var existing = FindBackup(key, payload);
            var item = new BackupItem
            {
                FileName = payload.FileName,
                Hash = payload.Hash,
                OrginPath = payload.OriginPath,
                BackupPath = payload.BackupPath,
                BackupTime = payload.BackupTime
            };
            if (existing is null)
            {
                BackupItems.Add(item);
                continue;
            }

            // Keep a newer local value that has not reached the log yet.
            var incoming = SharedRecordCodec.GetVersion(true, value);
            var current = SharedRecordCodec.GetVersion(true, SharedRecordCodec.EncodeBackup(existing));
            if (!incoming.Supersedes(current)) continue;

            BackupItems[BackupItems.IndexOf(existing)] = item;
        }
    }

    /// <summary>
    ///     Builds the identity of a backup payload: the source path and the hash.
    /// </summary>
    /// <param name="hash">The hash of the backed-up content</param>
    /// <param name="originPath">The original path of the backed-up file</param>
    /// <returns>The normalized identity</returns>
    private static string IdentityOf(string hash, string originPath)
    {
        return hash.Trim().ToLowerInvariant() + '|' + originPath.Trim().ToLowerInvariant();
    }

    /// <summary>
    ///     Finds the record that a replicated payload updates or deletes.
    /// </summary>
    /// <param name="key">The replicated record key</param>
    /// <param name="payload">The decoded backup payload</param>
    /// <returns>The matching record, or null when the record is not present</returns>
    /// <remarks>
    ///     Records written before the source path became part of the identity are keyed by their
    ///     backup file only; those keys are matched by the file so that an old update or tombstone
    ///     still reaches the record it was written for.
    /// </remarks>
    private IBackupItem? FindBackup(string key, BackupPayload payload)
    {
        var match = BackupItems.FirstOrDefault(x => HasSameIdentity(x, payload.Hash, payload.OriginPath));
        if (match is not null || key.Contains('|')) return match;

        return BackupItems.FirstOrDefault(x =>
            string.Equals(x.BackupPath, payload.BackupPath, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Tells whether a record describes the same source content as a payload.
    /// </summary>
    /// <param name="item">The record to compare</param>
    /// <param name="hash">The hash of the source content</param>
    /// <param name="originPath">The original path of the source file</param>
    /// <returns>True when the record and the payload describe the same source content</returns>
    private static bool HasSameIdentity(IBackupItem item, string hash, string originPath)
    {
        return string.Equals(item.Hash, hash, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(item.OrginPath, originPath, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Schedules a debounced settings save so record changes reach AppSettings.json while
    ///     the application is running instead of only when the last instance exits.
    /// </summary>
    private void ScheduleSave()
    {
        var source = new CancellationTokenSource();
        Interlocked.Exchange(ref saveDebounceSource, source)?.Cancel();
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(SaveDebounce, source.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            SaveSettings();
        }, source.Token);
    }

    /// <summary>
    ///     Persists the shared settings from the leader when the records actually changed.
    /// </summary>
    private void SaveSettings()
    {
        if (!leadership.IsLeader) return; // A follower never writes the shared settings file
        try
        {
            InvokeOnUiThread(() =>
            {
                var signature = CreateSignature();
                if (string.Equals(signature, lastSavedSignature, StringComparison.Ordinal)) return;
                settingsPersistence.Save(appSettings);
                lastSavedSignature = signature;
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to persist shared records");
        }
    }

    /// <summary>
    ///     Builds a signature of the current shared records to detect redundant saves.
    /// </summary>
    /// <returns>A deterministic signature of the recent file and backup collections</returns>
    private string CreateSignature()
    {
        var builder = new StringBuilder();
        foreach (var item in RecentItems.OrderBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase))
            builder.Append(item.FilePath).Append('|').Append(item.OpenedTime.Ticks).Append(';');
        builder.Append('#');
        foreach (var item in BackupItems.OrderBy(x => x.BackupPath, StringComparer.OrdinalIgnoreCase))
            builder.Append(item.BackupPath).Append('|').Append(item.OrginPath).Append('|')
                .Append(item.Hash).Append('|').Append(item.BackupTime.Ticks).Append(';');
        return builder.ToString();
    }

    /// <summary>
    ///     Hands a local mutation to the publisher and tracks it until it is committed.
    /// </summary>
    /// <param name="command">The record mutation to publish</param>
    private void Publish(SharedRecordCommand command)
    {
        var target = Volatile.Read(ref recordPublisher);
        if (target is null) return;

        lock (pendingKeys)
        {
            if (pendingKeys.Add(command.Key)) Interlocked.Increment(ref pendingWrites);
        }

        target.Publish(command);
    }

    /// <summary>
    ///     Runs an action on the UI thread, or immediately when no dispatcher is available.
    /// </summary>
    /// <param name="action">The action to run</param>
    private static void InvokeOnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) action();
        else dispatcher.Invoke(action);
    }
}