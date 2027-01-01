namespace Witcher3StringEditor.Serialization.W3Strings.Container;

/// <summary>
///     One string of a container: the id it is stored under, its text, and its slot in the string buffer.
/// </summary>
/// <remarks>
///     The fields are filled in the order the container holds them: the slot is needed before the text can
///     be fetched, and the id stays obfuscated until the language key is known.
/// </remarks>
internal sealed class W3StringEntry
{
    /// <summary>
    ///     The id the text is stored under, which a key of the key block resolves to.
    /// </summary>
    public uint Id { get; set; }

    /// <summary>
    ///     The decoded text.
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    ///     The offset of the text in the string buffer, in the units the container counts in.
    /// </summary>
    public uint Offset { get; set; }

    /// <summary>
    ///     The length of the text in the string buffer, in the units the container counts in.
    /// </summary>
    public uint Length { get; set; }

    /// <summary>
    ///     Returns the id and the text of the entry, separated by a colon.
    /// </summary>
    /// <returns>A string in the form "Id: Value".</returns>
    public override string ToString()
    {
        return $"{Id}: {Value}"; // The id followed by the decoded text
    }
}