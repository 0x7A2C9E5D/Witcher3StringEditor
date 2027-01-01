using System.IO;
using System.Security.Cryptography;
using CommunityToolkit.Diagnostics;
using Serilog;
using Witcher3StringEditor.Cluster.Runtime;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Models;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Provides backup functionality for files, with records replicated across instances.
/// </summary>
internal class BackupService(ISharedRecordsCoordinator sharedRecords) : IBackupService
{
    /// <summary>
    ///     Creates a backup of the specified file.
    /// </summary>
    /// <param name="filePath">The path of the file whose content is backed up.</param>
    /// <returns>
    ///     <c>true</c> when the content is backed up, by this call or one that came before it;
    ///     <c>false</c> when the backup could not be taken.
    /// </returns>
    /// <remarks>
    ///     The hash of the content names the backup file, while the source path tells whether a record
    ///     exists: the same file with the same content is never recorded twice, whereas another file
    ///     that holds the same content gets a record of its own that points at the same backup file,
    ///     so many records can share one copy of the bytes. The record and the backup file outlive each
    ///     other, so the copy is ensured first and the record is only added when there is none yet;
    ///     either order of loss therefore ends with a record pointing at a file that holds the content.
    /// </remarks>
    public async Task<bool> Backup(string filePath)
    {
        try
        {
            var hash = await ValidateAndComputeHash(filePath);
            Directory.CreateDirectory(AppPaths.BackupDirectory);

            // One pass over the records of the content: it tells whether the source is recorded
            // already and which backup file the content is stored in.
            IBackupItem? record = null;
            IBackupItem? sameContent = null;
            foreach (var item in sharedRecords.BackupItems)
            {
                if (!string.Equals(item.Hash, hash, StringComparison.OrdinalIgnoreCase)) continue;

                sameContent ??= item;
                if (!string.Equals(item.OrginPath, filePath, StringComparison.OrdinalIgnoreCase)) continue;

                record = item;
                break;
            }

            var backupPath = (record ?? sameContent)?.BackupPath ??
                             Path.Combine(AppPaths.BackupDirectory, $"{hash}.bak");

            await EnsureBackupFile(filePath, backupPath, hash);

            // The source may be written while it is copied, so the copy is checked before it is
            // recorded: bytes that do not match the hash must not be registered under it.
            if (!MatchesHash(backupPath, hash))
            {
                Log.Warning("The file changed while it was backed up: {Path}", filePath);
                return false;
            }

            if (record is not null)
            {
                Log.Debug("Backup skipped, an identical backup already exists: {Path}", filePath);
                return true;
            }

            sharedRecords.UpsertBackup(new BackupItem
            {
                FileName = Path.GetFileName(filePath),
                Hash = hash,
                OrginPath = filePath,
                BackupPath = backupPath,
                BackupTime = DateTime.Now
            });
            Log.Information("Backup file: {Path}", filePath);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to backup file: {Path}", filePath);
            return false;
        }
    }

    /// <summary>
    ///     Restores a file from the specified backup item.
    /// </summary>
    /// <param name="backupItem">The backup to restore.</param>
    /// <returns><c>true</c> when the content was written back to the original path.</returns>
    /// <remarks>
    ///     The backup file is compared with the hash stored in the record first, so a copy that lost its
    ///     content is not written over the original file. The original folder is created when it no
    ///     longer exists, so a backup of a deleted mod folder can still be restored.
    /// </remarks>
    public bool Restore(IBackupItem backupItem)
    {
        try
        {
            // Only restore a backup whose file still matches the hash stored in its record
            Guard.IsTrue(File.Exists(backupItem.BackupPath));
            Guard.IsTrue(MatchesHash(backupItem.BackupPath, backupItem.Hash));
            var folder = Path.GetDirectoryName(backupItem.OrginPath);
            Guard.IsNotNullOrWhiteSpace(folder);
            // Recreate the original folder when a deleted mod folder is being restored
            Directory.CreateDirectory(folder);
            File.Copy(backupItem.BackupPath, backupItem.OrginPath, true);
            Log.Information("Restore backup file: {FileName}", backupItem.OrginPath);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to restore backup item: {Path}", backupItem.OrginPath);
            return false;
        }
    }

    /// <summary>
    ///     Deletes the specified backup item.
    /// </summary>
    /// <param name="backupItem">The backup record to delete.</param>
    /// <returns><c>true</c> when the record was deleted.</returns>
    /// <remarks>
    ///     The record always goes away, while its file is only removed once no record is left that points
    ///     at it: records of different sources that hold the same content share one backup file, and
    ///     deleting one of them must not take the content the others still offer. The record is removed
    ///     first, so the remaining records are counted without it; the log reports that remaining count,
    ///     not the references that existed before the deletion. A file that cannot be removed is left for
    ///     the next backup of the same content.
    /// </remarks>
    public bool Delete(IBackupItem backupItem)
    {
        try
        {
            sharedRecords.DeleteBackup(backupItem);

            // Counted after the record is gone, so the count holds only the records that still offer the file.
            var remaining = sharedRecords.BackupItems.Count(x =>
                string.Equals(x.BackupPath, backupItem.BackupPath, StringComparison.OrdinalIgnoreCase));

            if (remaining == 0)
                DeleteBackupFile(backupItem.BackupPath);

            Log.Information(
                "Delete backup record: {Path} (backup file kept: {Kept}, remaining records: {Remaining})",
                backupItem.OrginPath, remaining > 0, remaining);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to delete backup item: {Path}", backupItem.BackupPath);
            return false;
        }
    }

    /// <summary>
    ///     Compares a backup file with the hash stored in its record.
    /// </summary>
    /// <param name="backupPath">The backup file to read.</param>
    /// <param name="hash">The hash stored in the record.</param>
    /// <returns><c>true</c> when the content matches the hash, or when the record carries no hash.</returns>
    private static bool MatchesHash(string backupPath, string hash)
    {
        if (string.IsNullOrWhiteSpace(hash)) return true; // A record without a hash cannot be checked

        var storedHash = ComputeSha256HashCore(backupPath);
        return !string.IsNullOrEmpty(storedHash) &&
               string.Equals(storedHash, hash, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Removes a backup file that no record points at anymore.
    /// </summary>
    /// <param name="backupPath">The backup file to remove</param>
    /// <remarks>
    ///     A file that cannot be removed stays and is reused by the next backup of the same content,
    ///     so the deletion of the record is not reported as failed because of it.
    /// </remarks>
    private static void DeleteBackupFile(string backupPath)
    {
        // A missing file needs no removal
        if (!File.Exists(backupPath)) return;

        try
        {
            File.Delete(backupPath);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to remove the backup file, it is reused by the next backup: {Path}",
                backupPath);
        }
    }

    /// <summary>
    ///     Makes sure the backup file holds the content.
    /// </summary>
    /// <param name="filePath">The file whose content is backed up.</param>
    /// <param name="backupPath">The file that is meant to hold the content.</param>
    /// <param name="hash">The hash of the content being backed up.</param>
    /// <remarks>
    ///     A missing file is written. An existing file is checked against the hash first: a leftover of
    ///     an interrupted write does not hold the content, so it is written again instead of being used
    ///     or registered as it is.
    /// </remarks>
    private static async Task EnsureBackupFile(string filePath, string backupPath, string hash)
    {
        // Reuse an existing backup file only when it still holds the expected content
        if (File.Exists(backupPath))
        {
            var storedHash = await ComputeSha256Hash(backupPath);
            if (string.Equals(storedHash, hash, StringComparison.OrdinalIgnoreCase))
                return;

            Log.Warning("Backup file did not hold its content and is written again: {Path}", backupPath);
        }

        File.Copy(filePath, backupPath, true);
        Log.Information("Backup copy written: {Path}", backupPath);
    }

    /// <summary>
    ///     Compute the hash of the file that is about to be backed up.
    /// </summary>
    /// <param name="filePath">The file whose content is backed up.</param>
    /// <returns>The SHA-256 hash of the file's content, in lowercase hexadecimal.</returns>
    /// <exception cref="ArgumentException">Thrown when the file is missing.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the content cannot be read.</exception>
    private static async Task<string> ValidateAndComputeHash(string filePath)
    {
        // Make sure the source exists and its content was hashed successfully
        Guard.IsTrue(File.Exists(filePath));
        var hash = await ComputeSha256Hash(filePath);
        Guard.IsNotNullOrWhiteSpace(hash);
        return hash;
    }

    /// <summary>
    ///     Computes the SHA-256 hash of a file's content.
    /// </summary>
    /// <param name="filePath">The file to read.</param>
    /// <returns>The hash in lowercase hexadecimal, or an empty string when the file cannot be read.</returns>
    private static Task<string> ComputeSha256Hash(string filePath)
    {
        // Hash the file on a background thread so the caller is not blocked by file IO
        return Task.Run(() => ComputeSha256HashCore(filePath));
    }

    /// <summary>
    ///     Reads a file and returns the SHA-256 hash of its content.
    /// </summary>
    /// <param name="filePath">The file to read.</param>
    /// <returns>The hash in lowercase hexadecimal, or an empty string when the file cannot be read.</returns>
    private static string ComputeSha256HashCore(string filePath)
    {
        try
        {
            // Stream the file through SHA-256 and return the hash in lowercase hexadecimal
            using var stream = File.OpenRead(filePath);
            return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to compute SHA256 hash: {Path}", filePath);
            return string.Empty;
        }
    }
}