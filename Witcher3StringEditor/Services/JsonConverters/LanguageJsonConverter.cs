using System.Text.Json;
using System.Text.Json.Serialization;
using Witcher3StringEditor.Contracts.W3Strings;

namespace Witcher3StringEditor.Services.JsonConverters;

/// <summary>
///     JSON converter for The Witcher 3 languages
///     Stores a language as its content-file code, for example "cn"
/// </summary>
internal class LanguageJsonConverter : JsonConverter<W3Language>
{
    /// <summary>
    ///     Reads a language from its content-file code, its culture code or its name
    ///     Anything else falls back to English so that an outdated or hand-edited settings file
    ///     cannot stop the application from starting
    /// </summary>
    /// <param name="reader">The reader positioned at the language value.</param>
    /// <param name="typeToConvert">The language type being converted.</param>
    /// <param name="options">The serializer options, which are not used by this converter.</param>
    /// <returns>The matching language, or the default language when the value is unknown or not a string.</returns>
    public override W3Language Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        // Read the code from a JSON string and fall back to the default language when it is unknown
        return reader.TokenType == JsonTokenType.String
            ? W3Language.FromCode(reader.GetString()) ?? W3Language.Default
            : W3Language.Default;
    }

    /// <summary>
    ///     Writes a language as its content-file code
    /// </summary>
    /// <param name="writer">The writer that receives the language value.</param>
    /// <param name="value">The language to write.</param>
    /// <param name="options">The serializer options, which are not used by this converter.</param>
    public override void Write(
        Utf8JsonWriter writer,
        W3Language value,
        JsonSerializerOptions options)
    {
        // Store the language by its content-file code, for example "cn"
        writer.WriteStringValue(value.Code);
    }
}