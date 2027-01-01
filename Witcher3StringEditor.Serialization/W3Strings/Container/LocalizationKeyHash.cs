using System.Text;

namespace Witcher3StringEditor.Serialization.W3Strings.Container;

/// <summary>
///     The hash of one localization key, which the game resolves key by.
/// </summary>
internal sealed class LocalizationKeyHash
{
    /// <summary>
    ///     Holds the hash a localization key name produced.
    /// </summary>
    /// <param name="hash">The hash the key resolves to.</param>
    private LocalizationKeyHash(uint hash)
    {
        Hash = hash; // The hash is immutable once computed
    }

    /// <summary>
    ///     The hash the key resolves to, which keys the entries of a container.
    /// </summary>
    public uint Hash { get; }

    /// <summary>
    ///     Computes the hash of a localization key: the name in lowercase, over its UTF-16 code units,
    ///     multiplying by 31 and adding one code unit at a time.
    /// </summary>
    /// <param name="key">The localization key to hash.</param>
    /// <returns>The hash of the key.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the key is null.</exception>
    public static LocalizationKeyHash Of(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var lower = key.ToLowerInvariant(); // The hash is computed over the lowercase name
        var utf16 = Encoding.Unicode.GetBytes(lower); // The UTF-16LE bytes of the name
        uint hash = 0;
        for (var i = 0; i < utf16.Length; i += 2)
        {
            // Reassemble one UTF-16 code unit from its two little-endian bytes
            var unit = (uint)(utf16[i] | (utf16[i + 1] << 8));
            hash = unchecked(hash * 31 + unit); // Multiply by 31 and add the code unit
        }

        return new LocalizationKeyHash(hash);
    }
}