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
    ///     and the backup file outlive each other, which leaves three combinations to handle, and each of
    ///     them ends with one record pointing at a file that holds the content.
    /// </remarks>
    public async Task<bool> Backup(string filePath)
    {
        try
        {
            var hash = await ValidateAndGetHash(filePath);
            Directory.CreateDirectory(AppPaths.BackupDirectory);

            var backupPath = GetBackupPath(hash);
            var record = FindByHash(hash);

            // The record and the file outlive each other, which leaves the three cases below.
            if (record is not null)
                return BackupExistingRecord(record, filePath);

            return File.Exists(backupPath)
                ? await BackupExistingFile(backupPath, filePath, hash)
                : BackupNewContent(filePath, backupPath, hash);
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
    ///     Backs up content whose record already exists.
    /// </summary>
    /// <param name="record">The record that holds the content's hash.</param>
    /// <param name="filePath">The file whose content is backed up.</param>
    /// <returns><c>true</c>, because the content is backed up once this method returns.</returns>
    /// <remarks>
    ///     The record is kept as it is: the content it stands for has not changed, so the entry the user
    ///     sees stays the same. Only a file that went missing is written again, under the record's path,
    ///     so that the record can still be restored.
    /// </remarks>
    private static bool BackupExistingRecord(IBackupItem record, string filePath)
    {
        if (!File.Exists(record.BackupPath))
        {
            File.Copy(filePath, record.BackupPath);
            Log.Information("Backup copy was missing and has been written again: {Path}", record.BackupPath);
        }

        Log.Debug("Backup skipped, an identical backup already exists: {Path}", filePath);
        return true;
    }

    /// <summary>
    ///     Backs up content whose file already exists but whose record was lost.
    /// </summary>
    /// <param name="backupPath">The backup file named after the content's hash.</param>
    /// <param name="filePath">The file whose content is backed up.</param>
    /// <param name="hash">The hash of the content to back up.</param>
    /// <returns><c>true</c> when the record was registered.</returns>
    /// <remarks>
    ///     The file is registered as it is instead of copying the content in again. A file that no longer
    ///     holds that content (the leftover of an interrupted write, for example) is written again first.
    /// </remarks>
    private async Task<bool> BackupExistingFile(string backupPath, string filePath, string hash)
    {
        if (!await HasContent(backupPath, hash))
        {
            File.Copy(filePath, backupPath, true);
            Log.Information("Backup file did not hold its content and was written again: {Path}", backupPath);
        }

        Log.Information("Backup file exists without a record, registering it: {Path}", backupPath);
        return RegisterBackup(backupPath, filePath, hash);
    }

    /// <summary>
    ///     Backs up content that has neither a record nor a file yet.
    /// </summary>
    /// <param name="filePath">The file whose content is backed up.</param>
    /// <param name="backupPath">The backup file named after the content's hash.</param>
    /// <param name="hash">The hash of the content to back up.</param>
    /// <returns><c>true</c> when the record was registered.</returns>
    private bool BackupNewContent(string filePath, string backupPath, string hash)
    {
        File.Copy(filePath, backupPath);
        return RegisterBackup(backupPath, filePath, hash);
    }

    /// <summary>
    ///     Determines whether a file holds the given content.
    /// </summary>
    /// <param name="filePath">The file to read.</param>
    /// <param name="hash">The hash the content must have.</param>
    /// <returns><c>true</c> when the file's hash equals the given one.</returns>
    private static async Task<bool> HasContent(string filePath, string hash)
    {
        var storedHash = await ComputeSha256Hash(filePath);
        return string.Equals(storedHash, hash, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Reads the hash of the file that is about to be backed up.
    /// </summary>
    /// <param name="filePath">The file whose content is backed up.</param>
    /// <returns>The SHA-256 hash of the file's content, in lowercase hexadecimal.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the file is missing or cannot be read.</exception>
    private static async Task<string> ValidateAndGetHash(string filePath)
    {
        Guard.IsTrue(File.Exists(filePath));
        var hash = await ComputeSha256Hash(filePath);
        Guard.IsNotNullOrWhiteSpace(hash);
        return hash;
    }

    /// <summary>
    ///     Finds the record that already holds the given content.
    /// </summary>
    /// <param name="hash">The hash of the content to back up.</param>
    /// <returns>The record with that hash, or <c>null</c> when the content is not backed up yet.</returns>
    /// <remarks>
    ///     Only the hash is compared: the same bytes are one backup no matter which file they were read
    ///     from, and a hash names at most one backup.
    /// </remarks>
    private IBackupItem? FindByHash(string hash)
    {
        return sharedRecords.BackupItems.FirstOrDefault(x =>
            string.Equals(x.Hash, hash, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Gets the path a backup file with the given hash has.
    /// </summary>
    /// <param name="hash">The hash of the backed up content.</param>
    /// <returns>The path of the backup file, named after the hash so that one content has one file.</returns>
    private static string GetBackupPath(string hash)
    {
        return Path.Combine(AppPaths.BackupDirectory, $"{hash}.bak");
    }

    /// <summary>
    ///     Registers a backup file that is already in place.
    /// </summary>
    /// <param name="backupPath">The file that holds the backed up content.</param>
    /// <param name="filePath">The file the content was read from.</param>
    /// <param name="hash">The hash of the backed up content.</param>
    /// <returns><c>true</c> when the record was registered.</returns>
    private bool RegisterBackup(string backupPath, string filePath, string hash)
    {
        sharedRecords.UpsertBackup(CreateBackupItem(backupPath, filePath, hash));
        Log.Information("Backup file: {Path}", filePath);
        return true;
    }

    /// <summary>
    ///     Creates the record that describes a backup file.
    /// </summary>
    /// <param name="backupPath">The file that holds the backed up content.</param>
    /// <param name="filePath">The file the content was read from.</param>
    /// <param name="hash">The hash of the backed up content.</param>
    /// <returns>The record to register for the backup file.</returns>
    private static BackupItem CreateBackupItem(string backupPath, string filePath, string hash)
    {
        return new BackupItem
        {
            FileName = Path.GetFileName(filePath),
            Hash = hash,
            OrginPath = filePath,
            BackupPath = backupPath,
            BackupTime = DateTime.Now
        };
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