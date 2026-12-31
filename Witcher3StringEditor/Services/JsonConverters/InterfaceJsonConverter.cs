using System.Text.Json;
using System.Text.Json.Serialization;

namespace Witcher3StringEditor.Services.JsonConverters;

/// <summary>
///     JSON converter for interfaces
/// </summary>
/// <typeparam name="TInterface">The interface type handled by this converter.</typeparam>
/// <typeparam name="TImpl">The concrete implementation type used when reading and writing values.</typeparam>
internal class InterfaceJsonConverter<TInterface, TImpl> : JsonConverter<TInterface>
    where TImpl : TInterface
{
    /// <summary>
    ///     Reads an interface from JSON
    /// </summary>
    /// <param name="reader">The reader positioned at the interface value.</param>
    /// <param name="typeToConvert">The interface type being converted.</param>
    /// <param name="options">The serializer options passed to the inner deserializer.</param>
    /// <returns>The deserialized implementation as the interface, or <c>null</c> when the JSON is null.</returns>
    public override TInterface? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        // Deserialize the concrete implementation and return it as the interface
        return JsonSerializer.Deserialize<TImpl>(ref reader, options);
    }

    /// <summary>
    ///     Writes an interface to JSON
    /// </summary>
    /// <param name="writer">The writer that receives the serialized value.</param>
    /// <param name="value">The interface value to write.</param>
    /// <param name="options">The serializer options passed to the inner serializer.</param>
    public override void Write(
        Utf8JsonWriter writer,
        TInterface value,
        JsonSerializerOptions options)
    {
        // Serialize using the runtime implementation type, since interfaces carry no properties
        JsonSerializer.Serialize(writer, value, value!.GetType(), options);
    }
}