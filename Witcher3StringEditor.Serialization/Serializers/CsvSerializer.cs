using System.Text;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Serialization.Models;

namespace Witcher3StringEditor.Serialization.Serializers;

/// <summary>
///     Provides CSV serialization functionality for The Witcher 3 string items
/// </summary>
public class CsvSerializer(IBackupService backupService) : W3StringSerializerBase(backupService)
{
    /// <summary>
    ///     The CSV file format
    /// </summary>
    protected override W3StringFileFormat Format =>
        W3StringFileFormat.Csv; // This serializer reads and writes CSV files

    /// <summary>
    ///     Deserializes The Witcher 3 string items from a CSV file
    /// </summary>
    /// <param name="filePath">The path to the CSV file to deserialize</param>
    /// <returns>
    ///     A task that represents the asynchronous deserialize operation.
    ///     The task result contains the deserialized The Witcher 3 string items
    /// </returns>
    /// <exception cref="Exception">Thrown when the file could not be read</exception>
    public override async Task<IReadOnlyList<IW3StringItem>> Deserialize(string filePath)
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
    ///     Writes the string items as CSV lines, with the language metadata header
    /// </summary>
    /// <param name="w3StringItems">The Witcher 3 string items to serialize</param>
    /// <param name="options">The serialization options containing the target language</param>
    /// <returns>The stream holding the CSV content</returns>
    protected override async Task<Stream?> SerializeContentAsync(IReadOnlyList<IW3StringItem> w3StringItems,
        W3StringSerializationOptions options)
    {
        var stream = new MemoryStream();
        var languageName = options.TargetW3Language.Code.ToLowerInvariant();
        // A magic of zero means the stored text is not obfuscated, so it is cleartext
        var csvLanguageIdentifier = options.TargetW3Language.Magic == 0
            ? "cleartext" // Special case: unobfuscated languages
            : languageName; // Default: use language name
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true);
        await WriteCsvContentAsync(writer, w3StringItems, csvLanguageIdentifier);
        return stream;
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