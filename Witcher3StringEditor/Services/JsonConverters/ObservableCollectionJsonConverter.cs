using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Witcher3StringEditor.Services.JsonConverters;

/// <summary>
///     JSON converter for ObservableCollection
/// </summary>
/// <typeparam name="T">The element type of the collection.</typeparam>
internal class ObservableCollectionJsonConverter<T> : JsonConverter<ObservableCollection<T>>
{
    /// <summary>
    ///     Reads an ObservableCollection from JSON
    /// </summary>
    /// <param name="reader">The reader positioned at the JSON array.</param>
    /// <param name="typeToConvert">The collection type being converted.</param>
    /// <param name="options">The serializer options passed to the inner deserializer.</param>
    /// <returns>The collection built from the JSON array.</returns>
    public override ObservableCollection<T> Read(ref Utf8JsonReader reader, Type typeToConvert,
        JsonSerializerOptions options)
    {
        // Materialize the JSON array into a new observable collection
        return [.. JsonSerializer.Deserialize<List<T>>(ref reader, options)!];
    }

    /// <summary>
    ///     Writes an ObservableCollection to JSON
    /// </summary>
    /// <param name="writer">The writer that receives the serialized collection.</param>
    /// <param name="value">The collection to write.</param>
    /// <param name="options">The serializer options passed to the inner serializer.</param>
    public override void Write(Utf8JsonWriter writer, ObservableCollection<T> value, JsonSerializerOptions options)
    {
        // Serialize the collection as a plain sequence of elements
        JsonSerializer.Serialize(writer, value.AsEnumerable(), options);
    }
}