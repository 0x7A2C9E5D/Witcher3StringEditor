using System.Globalization;
using Witcher3StringEditor.Serialization.Models;
using Witcher3StringEditor.Serialization.W3Strings.Container;

namespace Witcher3StringEditor.Serialization.Serializers;

/// <summary>
///     Extensions on <see cref="W3StringsContainer" /> that turn its entries into string items,
///     the reverse of <see cref="W3StringsContainerBuilder" />.
/// </summary>
internal static class W3StringsContainerExtensions
{
    /// <summary>
    ///     Turns the entries of a container into the items they are shown as.
    /// </summary>
    /// <param name="container">The container to get the items of.</param>
    /// <returns>The items of the container, in container order.</returns>
    public static List<W3StringItem> ToItems(this W3StringsContainer container)
    {
        // Block 2 maps a localization-key hash to an id. A hash of zero means "no key" and is passed over,
        // and an id can carry several keys, so the first hash found is the one shown next to the entry.
        var keyHashes = new Dictionary<uint, uint>(container.Keys.Count);
        foreach (var key in container.Keys.Where(key => key.KeyHash != 0))
            keyHashes.TryAdd(key.Id, key.KeyHash);

        var items = new List<W3StringItem>(container.Strings.Count);
        items.AddRange(container.Strings.Select(entry => new W3StringItem
        {
            StrId = entry.Id.ToString(CultureInfo.InvariantCulture), // The string id, as text
            KeyName = string.Empty, // A container keeps hashes, not the names they were computed from
            KeyHex = keyHashes.TryGetValue(entry.Id, out var keyHash)
                ? keyHash.ToString("X8", CultureInfo.InvariantCulture)
                : string.Empty, // The localization key hash, when the entry has one
            Text = entry.Value // The decoded text
        }));
        return items;
    }
}