using System.Text;
using Serilog;
using Witcher3StringEditor.Contracts.Backups;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Serialization.W3Strings.Container;
using Witcher3StringEditor.Serialization.W3Strings.Storage;

namespace Witcher3StringEditor.Serialization.Serializers;

/// <summary>
///     Provides W3Strings serialization functionality for The Witcher 3 string items
///     This serializer uses the built-in W3Strings codec, so no external encoder/decoder tool is required
/// </summary>
public class W3StringsSerializer(IBackupService backupService) : W3StringSerializerBase(backupService)
{
    /// <summary>
    ///     The W3Strings container file format
    /// </summary>
    protected override W3StringFileFormat Format =>
        W3StringFileFormat.W3Strings; // This serializer reads and writes W3Strings containers

    /// <summary>
    ///     Deserializes The Witcher 3 string items from a W3Strings file
    ///     Parses the container directly with the built-in codec, which covers both the UTF-16 and the UTF-8 generations
    /// </summary>
    /// <param name="filePath">The path to the W3Strings file to deserialize</param>
    /// <returns>
    ///     A task that represents the asynchronous deserialize operation.
    ///     The task result contains the deserialized The Witcher 3 string items
    /// </returns>
    /// <exception cref="Exception">Thrown when the file could not be read</exception>
    public override async Task<IReadOnlyList<IW3StringItem>> Deserialize(string filePath)
    {
        return await Task.Run(() => ReadItems(filePath)); // Decode the container off the calling thread
    }

    /// <summary>
    ///     Encodes the string items into a W3Strings container with the built-in codec
    ///     This is the only place the content is checked: the other serializers write their formats as they
    ///     always did, and reading a file only decodes it
    /// </summary>
    /// <param name="w3StringItems">The Witcher 3 string items to serialize</param>
    /// <param name="options">
    ///     The serialization options containing the target language key and payload encoding
    /// </param>
    /// <returns>
    ///     The stream holding the encoded container, or <c>null</c> when the container holds an entry
    ///     the game could never reach
    /// </returns>
    protected override async Task<Stream?> SerializeContentAsync(IReadOnlyList<IW3StringItem> w3StringItems,
        W3StringSerializationOptions options)
    {
        // The version is the choice of this save rather than a fact of the container: it is what the
        // bytes of the texts are stored in, and it is handed to the writer with them.
        var version = ContainerVersion(options.Encoding); // Container version that stores the chosen encoding

        // The container is assembled and checked by the codec before anything is written, so a save
        // that cannot be written leaves the destination exactly as it was. What makes an item
        // unusable is a rule of the format, so it is not decided here. The builder logs every
        // anomaly it refuses the container for itself, one line per anomaly.
        var container = W3StringsContainerBuilder.Build(
            w3StringItems,
            options.TargetW3Language.Key); // The language key is what every id and text is obfuscated by
        if (container is null) return null; // The reasons are in the log, one per anomaly

        var stream = new MemoryStream();
        await W3StringsStorage.Of(container, version).WriteAsync(stream);
        Log.Information("Encoded {Count} item(s) as W3Strings v{Version}", w3StringItems.Count, version);
        return stream;
    }

    /// <summary>
    ///     Gets the container version that stores the given payload encoding
    /// </summary>
    /// <param name="encoding">The payload encoding to store</param>
    /// <returns>
    ///     The version of the UTF-8 generation, or the classic UTF-16LE one for every other encoding
    /// </returns>
    private static uint ContainerVersion(Encoding encoding)
    {
        // UTF-8 is stored by the UTF-8 generation; every other encoding uses the classic UTF-16LE layout
        return encoding.Equals(Encoding.UTF8) ? W3StringsStorage.FirstUtf8Version : W3StringsStorage.Utf16LeVersion;
    }

    /// <summary>
    ///     Reads every string entry of a container into The Witcher 3 string items
    /// </summary>
    /// <param name="filePath">The path to the W3Strings file to read</param>
    /// <returns>The string items of the container, in container order</returns>
    private static List<IW3StringItem> ReadItems(string filePath)
    {
        using var stream = File.OpenRead(filePath); // The codec reads a stream, the iw3StringSerializer knows the path
        var storage = W3StringsStorage.Read(stream); // The stored form: what the file holds, and where
        var container = storage.ToContainer(stream); // The texts themselves, fetched out of the same stream

        // The magic is all the container says about the language it was written for, and it is what the
        // ids and texts were decoded with. The version is the one its texts are stored in, which is the
        // one the file declares unless it declares one generation and holds the other: the container
        // itself holds no version, because the same texts are written for either generation.
        Log.Information("Read W3Strings v{Version} container (magic {Magic}) from {Path}", storage.Version,
            container.Magic == 0 ? "none" : $"0x{container.Magic:X8}",
            filePath); // Log the container facts

        // Reading only decodes: what the container says about itself is not checked here, the check
        // belongs to the save that would produce a w3strings file again.
        return [.. W3StringsItemReader.Read(container)];
    }
}