using CommunityToolkit.Diagnostics;
using Serilog;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Serializers.Abstractions;

namespace Witcher3StringEditor.Serializers;

/// <summary>
///     Provides CSV serialization functionality for The Witcher 3 string items
///     Implements ISerializer for the CSV file format
/// </summary>
public class CsvSerializer(IBackupService backupService) : IW3StringFileSerializer
{
    /// <summary>
    ///     Determines whether this iw3StringSerializer reads and writes the given file format
    /// </summary>
    /// <param name="w3StringFileFormat">The file format to check</param>
    /// <returns>True when the format is CSV</returns>
    public bool CanHandle(W3StringFileFormat w3StringFileFormat)
    {
        return w3StringFileFormat == W3StringFileFormat.Csv;
    }

    /// <summary>
    ///     Deserializes The Witcher 3 string items from a CSV file
    /// </summary>
    /// <param name="filePath">The path to the CSV file to deserialize</param>
    /// <returns>
    ///     A task that represents the asynchronous deserialize operation.
    ///     The task result contains the deserialized The Witcher 3 string items
    /// </returns>
    /// <exception cref="Exception">Thrown when the file could not be read</exception>
    public async Task<IReadOnlyList<IW3StringItem>> Deserialize(string filePath)
    {
        await using var fileStream = File.OpenRead(filePath); // Open file stream
        using var reader = new StreamReader(fileStream); // Create stream reader
        var items = new List<IW3StringItem>(); // Create list to store items
        while (await reader.ReadLineAsync() is { } line) // Read lines
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith(';')) continue; // Skip empty lines and comments
            var parts = line.Split('|'); // Split line into parts
            if (parts.Length < 4) continue; // Skip lines that hold no text at all
            items.Add(new W3StringItem // Create new string item
            {
                StrId = parts[0].Trim(), // Extract string ID
                KeyHex = parts[1].Trim(), // Extract key hex
                KeyName = parts[2].Trim(), // Extract key name
                // A text can hold the separator itself, which a line splits at as well, so everything after
                // the key name is the text: the parts beyond the fourth are joined back into it. It is kept
                // as it is written, down to its spaces: a text is the one field a caller owns
                Text = string.Join('|', parts, 3, parts.Length - 3) // Extract text
            });
        }

        return items; // Return list of items
    }

    /// <summary>
    ///     Serializes The Witcher 3 string items to a CSV file
    /// </summary>
    /// <param name="w3StringItems">The Witcher 3 string items to serialize</param>
    /// <param name="options">The serialization options containing output directory and target language information</param>
    /// <returns>
    ///     A task that represents the asynchronous serialize operation.
    ///     The task result indicates whether the serialization was successful
    /// </returns>
    public async Task<bool> Serialize(IReadOnlyList<IW3StringItem> w3StringItems, W3StringSerializationOptions options)
    {
        try
        {
            var languageName =
                options.TargetW3Language.Code.ToLowerInvariant(); // Lowercase content-file code for the filename
            // A magic of zero means the stored text is not obfuscated, so it is cleartext
            var csvLanguageIdentifier = options.TargetW3Language.Magic == 0
                ? "cleartext" // Special case: unobfuscated languages
                : languageName; // Default: use language name
            await WriteFileWithBackup(Path.Combine(options.OutputDirectory, $"{languageName}.csv"),
                writer => WriteCsvContentAsync(writer, w3StringItems,
                    csvLanguageIdentifier)); // Stream CSV to disk with backup
            return true; // Return success
        }
        catch (Exception ex)
        {
            Log.Error(ex, "An error occurred while serializing the CSV file"); // Log serialization errors
            return false; // Return failure
        }
    }

    /// <summary>
    ///     Writes content to a file with backup creation if the file already exists
    /// </summary>
    /// <param name="filePath">The path to the file to write</param>
    /// <param name="writeContentAsync">Writes the content to the opened writer</param>
    /// <returns>A task that represents the asynchronous write operation</returns>
    private async Task WriteFileWithBackup(string filePath, Func<TextWriter, Task> writeContentAsync)
    {
        if (File.Exists(filePath)) // If file exists
            Guard.IsTrue(await backupService.Backup(filePath)); // Create backup
        await using var writer = new StreamWriter(filePath); // Stream file; no whole-file buffer to retain
        await writeContentAsync(writer); // Write CSV lines
    }

    /// <summary>
    ///     Writes the CSV content line by line from a collection of The Witcher 3 string items
    /// </summary>
    /// <param name="writer">The writer receiving the lines</param>
    /// <param name="w3StringItems">The Witcher 3 string items to include in the CSV content</param>
    /// <param name="lang">The language identifier for the CSV metadata</param>
    /// <returns>A task that represents the asynchronous write operation</returns>
    private static async Task WriteCsvContentAsync(TextWriter writer, IReadOnlyCollection<IW3StringItem> w3StringItems,
        string lang)
    {
        await writer.WriteLineAsync($";meta[language={lang}]"); // W3Language metadata header
        await writer.WriteLineAsync("; id      |key(hex)|key(str)| text"); // CSV column headers
        foreach (var w3StringItem in w3StringItems) // Process each string item
            await writer.WriteLineAsync(
                $"{w3StringItem.StrId}|{w3StringItem.KeyHex}|{w3StringItem.KeyName}|{w3StringItem.Text}"); // CSV row format: StrId|KeyHex|KeyName|Text
    }
}