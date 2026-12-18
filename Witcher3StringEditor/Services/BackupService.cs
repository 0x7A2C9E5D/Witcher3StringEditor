using System.IO;
using System.Security.Cryptography;
using CommunityToolkit.Diagnostics;
using Serilog;
using Witcher3StringEditor.Cluster;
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
    ///     The hash of the content decides whether it is backed up: the same bytes are one backup no
    ///     matter which file they were read from, so a second record for them is never added. The record
    ///     and the backup file outlive each other, so the copy is ensured first and the record is only
    ///     added when there is none yet; either order of loss therefore ends with one record pointing at
    ///     a file that holds the content.
    /// </remarks>
    public async Task<bool> Backup(string filePath)
    {
        try
        {
            var hash = await ComputeSha256Hash(filePath);
            Directory.CreateDirectory(AppPaths.BackupDirectory);

            var record = sharedRecords.BackupItems.FirstOrDefault(x =>
                string.Equals(x.Hash, hash, StringComparison.OrdinalIgnoreCase));
            var backupPath = record?.BackupPath ?? Path.Combine(AppPaths.BackupDirectory, $"{hash}.bak");

            // One copy site: the file is written when it is missing, whether the record outlived its
            // file or the file outlived its record. An existing file is taken as it is; its name is the
            // hash of the content, so it is not hashed a second time.
            if (!File.Exists(backupPath))
            {
                File.Copy(filePath, backupPath);
                Log.Information("Backup copy written: {Path}", backupPath);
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
    ///     The original folder is created when it no longer exists, so a backup of a deleted mod folder
    ///     can still be restored.
    /// </remarks>
    public bool Restore(IBackupItem backupItem)
    {
        try
        {
            Guard.IsTrue(File.Exists(backupItem.BackupPath));
            var folder = Path.GetDirectoryName(backupItem.OrginPath);
            Guard.IsNotNullOrWhiteSpace(folder);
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
    ///     at it: records of the same source file may share one backup file, and deleting one of them must
    ///     not take the content the others still offer.
    /// </remarks>
    public bool Delete(IBackupItem backupItem)
    {
        try
        {
            var references = sharedRecords.BackupItems.Count(x =>
                string.Equals(x.BackupPath, backupItem.BackupPath, StringComparison.OrdinalIgnoreCase));
            if (references <= 1 && File.Exists(backupItem.BackupPath))
                File.Delete(backupItem.BackupPath);

            sharedRecords.DeleteBackup(backupItem);
            Log.Information("Delete backup record: {Path} (backup file kept: {Kept})", backupItem.OrginPath,
                references > 1);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to delete backup item: {Path}", backupItem.BackupPath);
            return false;
        }
    }

    /// <summary>
    ///     Computes the SHA-256 hash of a file's content.
    /// </summary>
    /// <param name="filePath">The file to read.</param>
    /// <returns>The hash in lowercase hexadecimal, or an empty string when the file cannot be read.</returns>
    private static async Task<string> ComputeSha256Hash(string filePath)
    {
        try
        {
            Guard.IsTrue(File.Exists(filePath));
            using var sha256 = SHA256.Create();
            await using var stream = File.OpenRead(filePath);
            var hash = await sha256.ComputeHashAsync(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to compute SHA256 hash: {Path}", filePath);
            return string.Empty;
        }
    }
}