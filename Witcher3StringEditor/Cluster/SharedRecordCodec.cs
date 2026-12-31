using System.Text.Json;
using Serilog;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.RecentFiles;

namespace Witcher3StringEditor.Cluster;

/// <summary>
///     Serializable payload of a recently opened file stored in the replicated log.
/// </summary>
/// <param name="FilePath">The path of the recently opened file</param>
/// <param name="OpenedTime">The time the file was opened</param>
/// <param name="IsMarked">Whether the entry is marked as a favorite</param>
/// <param name="IsDeleted">Whether the entry is a tombstone</param>
internal sealed record RecentFilePayload(
    string FilePath,
    DateTime OpenedTime,
    bool IsMarked,
    bool IsDeleted = false);

/// <summary>
///     Serializable payload of a backup record stored in the replicated log.
/// </summary>
/// <param name="FileName">The name of the backed-up file</param>
/// <param name="Hash">The hash of the backed-up file</param>
/// <param name="OriginPath">The original path of the backed-up file</param>
/// <param name="BackupPath">The path of the backup file</param>
/// <param name="BackupTime">The time the backup was created</param>
/// <param name="IsDeleted">Whether the entry is a tombstone</param>
internal sealed record BackupPayload(
    string FileName,
    string Hash,
    string OriginPath,
    string BackupPath,
    DateTime BackupTime,
    bool IsDeleted = false);

/// <summary>
///     Point-in-time view of the replicated records, keyed by normalized record keys.
/// </summary>
/// <param name="RecentFiles">The encoded recent file entries</param>
/// <param name="Backups">The encoded backup entries</param>
internal sealed record SharedRecordsSnapshot(
    IReadOnlyDictionary<string, string> RecentFiles,
    IReadOnlyDictionary<string, string> Backups);

/// <summary>
///     A record mutation broadcast to the other application instances. Upserts and tombstones
///     share the same shape; tombstones carry an <c>IsDeleted</c> flag inside the encoded value.
/// </summary>
/// <param name="Key">The normalized key of the record</param>
/// <param name="Value">The encoded record value</param>
/// <param name="IsBackup">True for a backup record, false for a recent file</param>
internal sealed record SharedRecordCommand(string Key, string Value, bool IsBackup);

/// <summary>
///     Conflict resolution metadata of an encoded record.
/// </summary>
/// <param name="Timestamp">The business time of the record or its deletion</param>
/// <param name="IsDeleted">Whether the record is a tombstone</param>
internal readonly record struct SharedRecordVersion(long Timestamp, bool IsDeleted)
{
    /// <summary>
    ///     Returns <see langword="true" /> when this version supersedes <paramref name="other" />.
    ///     A tombstone wins against a live record created at the same instant.
    /// </summary>
    /// <param name="other">The version to compare against</param>
    /// <returns>True when this version wins, false otherwise</returns>
    public bool Supersedes(SharedRecordVersion other)
    {
        // A newer timestamp always wins; at the same instant only a tombstone beats a live record
        return Timestamp > other.Timestamp || (Timestamp == other.Timestamp && IsDeleted && !other.IsDeleted);
    }
}

/// <summary>
///     Encodes and decodes shared records into the payloads exchanged between instances.
///     The application settings iw3StringSerializer is left untouched.
/// </summary>
internal static class SharedRecordCodec
{
    private const string RecentPrefix = "recent:";
    private const string BackupPrefix = "backup:";

    /// <summary>
    ///     Builds the normalized replication key for a recent file record.
    /// </summary>
    /// <param name="filePath">The path of the recently opened file</param>
    /// <returns>The normalized recent file key</returns>
    public static string RecentKey(string filePath)
    {
        // Prefix the trimmed, case-normalized path so the same file maps to one key everywhere
        return RecentPrefix + filePath.Trim().ToLowerInvariant();
    }

    /// <summary>
    ///     Builds the normalized replication key for a backup record. The source path and the hash
    ///     identify the record, so several records can point at one backup file that holds their
    ///     shared content.
    /// </summary>
    /// <param name="item">The backup item</param>
    /// <returns>The normalized backup key</returns>
    public static string BackupKey(IBackupItem item)
    {
        // Combine the normalized source path and hash so every record gets its own key
        return BackupPrefix + item.OrginPath.Trim().ToLowerInvariant() + '|' + item.Hash.Trim().ToLowerInvariant();
    }

    /// <summary>
    ///     Encodes a recent file entry for replication.
    /// </summary>
    /// <param name="entry">The recent file entry to encode</param>
    /// <returns>The serialized recent file payload</returns>
    public static string EncodeRecent(IRecentFileEntry entry)
    {
        // Serialize a live recent file payload with the current timestamp and mark flag
        return JsonSerializer.Serialize(new RecentFilePayload(
            entry.FilePath, entry.OpenedTime, entry.IsMarked));
    }

    /// <summary>
    ///     Encodes a backup entry for replication.
    /// </summary>
    /// <param name="item">The backup item to encode</param>
    /// <returns>The serialized backup payload</returns>
    public static string EncodeBackup(IBackupItem item)
    {
        // Serialize a live backup payload from the item fields
        return JsonSerializer.Serialize(new BackupPayload(
            item.FileName, item.Hash, item.OrginPath, item.BackupPath, item.BackupTime));
    }

    /// <summary>
    ///     Tombstone for a deleted recent file. Kept as a normal value so late joiners
    ///     receive a versioned deletion instead of re-seeding a stale record from disk.
    /// </summary>
    /// <param name="filePath">The path of the deleted recent file</param>
    /// <returns>The serialized tombstone payload</returns>
    public static string EncodeDeletedRecent(string filePath)
    {
        // Mark the payload as deleted and stamp it with the deletion time as its version
        return JsonSerializer.Serialize(new RecentFilePayload(
            filePath, DateTime.UtcNow, false, true));
    }

    /// <summary>
    ///     Tombstone for a deleted backup record.
    /// </summary>
    /// <param name="item">The backup item that was deleted</param>
    /// <returns>The serialized tombstone payload</returns>
    public static string EncodeDeletedBackup(IBackupItem item)
    {
        // Keep the identity fields and mark the payload as deleted at the current time
        return JsonSerializer.Serialize(new BackupPayload(
            item.FileName, item.Hash, item.OrginPath, item.BackupPath, DateTime.UtcNow, true));
    }

    /// <summary>
    ///     Decodes a replicated recent file payload.
    /// </summary>
    /// <param name="value">The serialized payload</param>
    /// <returns>The decoded payload, or null when it could not be read</returns>
    public static RecentFilePayload? DecodeRecent(string value)
    {
        // Delegate to the shared tolerant decoder
        return TryDecode<RecentFilePayload>(value);
    }

    /// <summary>
    ///     Decodes a replicated backup payload.
    /// </summary>
    /// <param name="value">The serialized payload</param>
    /// <returns>The decoded payload, or null when it could not be read</returns>
    public static BackupPayload? DecodeBackup(string value)
    {
        // Delegate to the shared tolerant decoder
        return TryDecode<BackupPayload>(value);
    }

    /// <summary>
    ///     Conflict resolution version: the business time for live records and the deletion
    ///     time for tombstones.
    /// </summary>
    /// <param name="isBackup">True for a backup record, false for a recent file</param>
    /// <param name="value">The encoded record value</param>
    /// <returns>The conflict resolution metadata of the record</returns>
    public static SharedRecordVersion GetVersion(bool isBackup, string value)
    {
        if (isBackup)
        {
            var payload = DecodeBackup(value);
            // Backup records are versioned by their backup time
            return payload is null
                ? new SharedRecordVersion(0L, false)
                : new SharedRecordVersion(payload.BackupTime.ToUniversalTime().Ticks, payload.IsDeleted);
        }

        // Recent files are versioned by their opened time
        var recent = DecodeRecent(value);
        return recent is null
            ? new SharedRecordVersion(0L, false)
            : new SharedRecordVersion(recent.OpenedTime.ToUniversalTime().Ticks, recent.IsDeleted);
    }

    /// <summary>
    ///     Deserializes a replicated payload, ignoring values that cannot be read.
    /// </summary>
    /// <typeparam name="T">The payload type to decode</typeparam>
    /// <param name="value">The serialized payload</param>
    /// <returns>The decoded payload, or the default value when it could not be read</returns>
    private static T? TryDecode<T>(string value)
    {
        try
        {
            // Deserialize the payload with the default JSON options
            return JsonSerializer.Deserialize<T>(value);
        }
        catch (JsonException ex)
        {
            // Log the unreadable value and let the caller skip it
            Log.Warning(ex, "Ignoring an unreadable shared record of type {RecordType}", typeof(T).Name);
            return default;
        }
    }
}