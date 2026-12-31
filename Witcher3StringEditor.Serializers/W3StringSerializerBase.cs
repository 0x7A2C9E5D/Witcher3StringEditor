using System.Security.Cryptography;
using Serilog;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Serializers.Abstractions;

namespace Witcher3StringEditor.Serializers;

/// <summary>
///     Provides the shared file-writing pipeline for The Witcher 3 string item serializers.
/// </summary>
/// <remarks>
///     Each derived serializer declares the format it handles and writes that format's bytes into the
///     memory stream it is given. The base class owns the destination path, the hash comparison, the
///     backup and to write: the new content is hashed in memory before anything touches the disk, so a
///     save that produces the same bytes as the existing file takes no backup and leaves the destination
///     alone. A changed file is backed up first, and a failed backup leaves the destination untouched.
///     Producing the content before the destination is opened also keeps a failed serialization from
///     truncating an existing file.
/// </remarks>
public abstract class W3StringSerializerBase(IBackupService backupService) : IW3StringSerializer
{
    /// <summary>
    ///     The format this serializer reads and writes.
    /// </summary>
    protected abstract W3StringFileFormat Format { get; }

    /// <summary>
    ///     Determines whether this serializer reads and writes the given file format.
    /// </summary>
    /// <param name="w3StringFileFormat">The file format to check.</param>
    /// <returns><c>true</c> when this serializer handles that format.</returns>
    public bool CanHandle(W3StringFileFormat w3StringFileFormat)
    {
        return w3StringFileFormat == Format; // Only the format this serializer declares is handled
    }

    /// <summary>
    ///     Deserializes The Witcher 3 string items from a file.
    /// </summary>
    /// <param name="filePath">The path to the file to deserialize.</param>
    /// <returns>The deserialized string items.</returns>
    public abstract Task<IReadOnlyList<IW3StringItem>> Deserialize(string filePath);

    /// <summary>
    ///     Serializes The Witcher 3 string items to a file of <see cref="Format" /> in the output directory.
    /// </summary>
    /// <param name="w3StringItems">The string items to serialize.</param>
    /// <param name="options">The serialization options containing the output directory and target language.</param>
    /// <returns>
    ///     A task that represents the asynchronous serialize operation.
    ///     The task result indicates whether the serialization was successful.
    /// </returns>
    public async Task<bool> Serialize(IReadOnlyList<IW3StringItem> w3StringItems, W3StringSerializationOptions options)
    {
        try
        {
            // The destination is named after the target language and the format's extension
            var filePath = Path.Combine(options.OutputDirectory,
                $"{options.TargetW3Language.Code.ToLowerInvariant()}{ExtensionOf(Format)}");
            // The content is produced in memory before the destination is touched
            await using var stream = await SerializeContentAsync(w3StringItems, options);
            if (stream is null) return false; // Nothing could be serialized, so nothing is written

            var hash = await ComputeHash(stream); // Hash the prepared content for comparison
            // An unchanged file is left alone: no backup and no write
            if (!await HasChangedAsync(filePath, hash)) return true;
            // A failed backup leaves the existing destination untouched
            if (!await BackupExistingFileAsync(filePath)) return false;

            await WriteContentToFileAsync(filePath, stream); // Replace the destination with the new content
            return true;
        }
        catch (Exception ex)
        {
            // The serialization failure is reported as a false result rather than thrown
            Log.Error(ex, "An error occurred while serializing the {Format} file", Format);
            return false;
        }
    }

    /// <summary>
    ///     Serializes the string items into a stream that holds this format's content.
    /// </summary>
    /// <param name="w3StringItems">The string items to serialize.</param>
    /// <param name="options">The serialization options.</param>
    /// <returns>
    ///     The stream of serialized content, or <c>null</c> when the items cannot be serialized, in which
    ///     case nothing is backed up or written to disk.
    /// </returns>
    protected abstract Task<Stream?> SerializeContentAsync(IReadOnlyList<IW3StringItem> w3StringItems,
        W3StringSerializationOptions options);

    /// <summary>
    ///     Answers whether the prepared content differs from the file already at the destination.
    /// </summary>
    /// <param name="filePath">The destination file.</param>
    /// <param name="newHash">The hash of the prepared content.</param>
    /// <returns>
    ///     <c>true</c> when the destination is missing or holds different content; <c>false</c> when the
    ///     save would not change it.
    /// </returns>
    private static async Task<bool> HasChangedAsync(string filePath, string newHash)
    {
        if (!File.Exists(filePath)) return true;

        if (!string.Equals(newHash, await ComputeHash(filePath), StringComparison.OrdinalIgnoreCase))
            return true;

        // An unchanged save has nothing to restore, so it takes no backup and leaves the file alone.
        Log.Debug("Skipped backup and write, content unchanged: {Path}", filePath);
        return false;
    }

    /// <summary>
    ///     Backs up the existing destination file when there is one.
    /// </summary>
    /// <param name="filePath">The destination file.</param>
    /// <returns><c>true</c> when the destination may be overwritten.</returns>
    private async Task<bool> BackupExistingFileAsync(string filePath)
    {
        // A missing destination needs no backup; an existing one may be replaced only when backed up
        return !File.Exists(filePath) || await backupService.Backup(filePath);
    }

    /// <summary>
    ///     Writes the prepared content to the destination file.
    /// </summary>
    /// <param name="filePath">The destination file.</param>
    /// <param name="content">The prepared content, read from its beginning.</param>
    private static async Task WriteContentToFileAsync(string filePath, Stream content)
    {
        await using var file = File.Create(filePath); // Create truncates the backed-up destination
        await content.CopyToAsync(file); // Copy the prepared content into the file
    }

    /// <summary>
    ///     Maps a file format to its file extension.
    /// </summary>
    /// <param name="format">The file format to map.</param>
    /// <returns>The extension used by files of that format.</returns>
    /// <exception cref="NotSupportedException">Thrown when the format has no known extension.</exception>
    private static string ExtensionOf(W3StringFileFormat format)
    {
        // Each supported format maps to the extension its files carry
        return format switch
        {
            W3StringFileFormat.Csv => ".csv", // CSV text files
            W3StringFileFormat.Excel => ".xlsx", // Excel workbooks
            W3StringFileFormat.W3Strings => ".w3strings", // W3Strings containers
            _ => throw new NotSupportedException($"File format not supported: {format}")
        };
    }

    /// <summary>
    ///     Computes the SHA-256 hash of a stream's content from its beginning.
    /// </summary>
    /// <param name="stream">The stream to read, left positioned at its beginning.</param>
    /// <returns>The hash in lowercase hexadecimal.</returns>
    private static async Task<string> ComputeHash(Stream stream)
    {
        stream.Position = 0; // Hash the whole content from its beginning
        try
        {
            return Convert.ToHexString(await SHA256.HashDataAsync(stream))
                .ToLowerInvariant(); // Lowercase hexadecimal hash
        }
        finally
        {
            stream.Position = 0; // Rewind so the caller can still read the content
        }
    }

    /// <summary>
    ///     Computes the SHA-256 hash of a file's content.
    /// </summary>
    /// <param name="filePath">The file to read.</param>
    /// <returns>The hash in lowercase hexadecimal.</returns>
    private static Task<string> ComputeHash(string filePath)
    {
        return Task.Run(async () =>
        {
            await using var stream = File.OpenRead(filePath); // Open the file for reading only
            return await ComputeHash(stream); // Hash it with the shared stream routine
        });
    }
}