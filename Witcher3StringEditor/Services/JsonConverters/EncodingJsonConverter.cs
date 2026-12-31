using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Witcher3StringEditor.Services.JsonConverters;

/// <summary>
///     JSON converter for text encodings
///     Stores an encoding as its web name, for example "utf-8"
/// </summary>
internal class EncodingJsonConverter : JsonConverter<Encoding>
{
    /// <summary>
    ///     Reads a text encoding from its web name
    ///     Anything that is not UTF-8 falls back to UTF-16LE, the default container encoding, so that
    ///     an outdated or hand-edited settings file cannot stop the application from starting
    /// </summary>
    /// <param name="reader">The reader positioned at the encoding value.</param>
    /// <param name="typeToConvert">The type being converted, which is <see cref="Encoding" />.</param>
    /// <param name="options">The serializer options, which are not used by this converter.</param>
    /// <returns>The UTF-8 encoding for "utf-8", otherwise the UTF-16LE encoding.</returns>
    public override Encoding Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        // Accept only UTF-8 by web name; any other value falls back to UTF-16LE
        var webName = reader.GetString();
        return string.Equals(webName, Encoding.UTF8.WebName, StringComparison.OrdinalIgnoreCase)
            ? Encoding.UTF8
            : Encoding.Unicode;
    }

    /// <summary>
    ///     Writes a text encoding as its web name
    /// </summary>
    /// <param name="writer">The writer that receives the encoding value.</param>
    /// <param name="value">The encoding to write.</param>
    /// <param name="options">The serializer options, which are not used by this converter.</param>
    public override void Write(
        Utf8JsonWriter writer,
        Encoding value,
        JsonSerializerOptions options)
    {
        // Store the encoding by its web name, for example "utf-8"
        writer.WriteStringValue(value.WebName);
    }
}