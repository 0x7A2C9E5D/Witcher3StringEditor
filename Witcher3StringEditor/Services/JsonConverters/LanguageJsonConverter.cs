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
    /// <param name="reader"></param>
    /// <param name="typeToConvert"></param>
    /// <param name="options"></param>
    /// <returns></returns>
    public override W3Language Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        return reader.TokenType == JsonTokenType.String
            ? W3Language.FromCode(reader.GetString()) ?? W3Language.Default
            : W3Language.Default;
    }

    /// <summary>
    ///     Writes a language as its content-file code
    /// </summary>
    /// <param name="writer"></param>
    /// <param name="value"></param>
    /// <param name="options"></param>
    public override void Write(
        Utf8JsonWriter writer,
        W3Language value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Code);
    }
}