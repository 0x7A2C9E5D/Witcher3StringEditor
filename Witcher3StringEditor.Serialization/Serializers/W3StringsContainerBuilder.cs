using System.Globalization;
using Serilog;
using Witcher3StringEditor.Contracts.W3Strings;
using Witcher3StringEditor.Serialization.W3Strings.Container;

namespace Witcher3StringEditor.Serialization.Serializers;

/// <summary>
///     Builds a <see cref="W3StringsContainer" /> from a list of string items.
/// </summary>
internal static class W3StringsContainerBuilder
{
    /// <summary>
    ///     Builds a container from the given items, or null when they cannot be written.
    /// </summary>
    /// <param name="items">The items to build the container from.</param>
    /// <param name="key">The language key of the container.</param>
    /// <returns>The built container, or null when the items are invalid.</returns>
    /// <remarks>
    ///     The version is not asked for here: it is chosen when the container is written.
    /// </remarks>
    public static W3StringsContainer? Build(IReadOnlyList<IW3StringItem> items, uint key)
    {
        // A container with duplicate string ids is refused, so no container is built
        if (HasDuplicateStrIds(items)) return null;
        var container = new W3StringsContainer { Key = key }; // The container the items are added to
        // Every item is added; any invalid item rejects the whole container
        return items.Any(item => !ProcessItem(item, container)) ? null : container;
    }

    /// <summary>
    ///     Parses the id of an item and adds its entries to the container.
    /// </summary>
    /// <param name="item">The item to process.</param>
    /// <param name="container">The container to add the item to.</param>
    /// <returns>True if the item is valid.</returns>
    private static bool ProcessItem(IW3StringItem item, W3StringsContainer container)
    {
        // The string id has to be a 32-bit unsigned integer
        if (uint.TryParse(item.StrId, out var id))
        {
            ResolveKeyAndAddEntry(container, id, item); // Resolve the key first, then add the entries
            return true;
        }

        Log.Error("String ID {StringId} is not a 32-bit unsigned integer",
            item.StrId); // An id that cannot be parsed makes the item invalid
        return false;
    }

    /// <summary>
    ///     Resolves the key of an item and adds its entries to the container.
    /// </summary>
    /// <param name="container">The container to add the entries to.</param>
    /// <param name="id">The id of the entries.</param>
    /// <param name="item">The item to add the entries for.</param>
    private static void ResolveKeyAndAddEntry(W3StringsContainer container, uint id, IW3StringItem item)
    {
        ResolveKey(item); // Normalize the key the item is written with
        AddEntry(container, id, item); // Add the item's entries under the parsed id
    }

    /// <summary>
    ///     Adds the string entry of an item, and its key entry when it carries a key.
    /// </summary>
    /// <param name="container">The container to add the entries to.</param>
    /// <param name="id">The id of the entries.</param>
    /// <param name="item">The item to add the entries for.</param>
    private static void AddEntry(W3StringsContainer container, uint id, IW3StringItem item)
    {
        // An item with no key gets no key entry: writing one with a hash of zero would leave an entry no
        // key can resolve to.
        if (GetCarriedKeyHash(item) is > 0) AddKeyEntry(container, id, item);
        AddStringEntry(container, id, item);
    }

    /// <summary>
    ///     Adds the string entry of an item to the container.
    /// </summary>
    /// <param name="container">The container to add the entry to.</param>
    /// <param name="id">The id of the entry.</param>
    /// <param name="item">The item to add the entry for.</param>
    private static void AddStringEntry(W3StringsContainer container, uint id, IW3StringItem item)
    {
        container.Strings.Add(CreateStringEntry(id, item)); // The text entry of the item
    }

    /// <summary>
    ///     Adds the key entry of an item to the container.
    /// </summary>
    /// <param name="container">The container to add the entry to.</param>
    /// <param name="id">The id of the entry.</param>
    /// <param name="item">The item to add the entry for.</param>
    private static void AddKeyEntry(W3StringsContainer container, uint id, IW3StringItem item)
    {
        container.Keys.Add(CreateKeyEntry(id, item)); // The localization key entry of the item
    }

    /// <summary>
    ///     Creates a string entry from an item.
    /// </summary>
    /// <param name="id">The id of the entry.</param>
    /// <param name="item">The item to create the entry from.</param>
    /// <returns>The created entry.</returns>
    private static W3StringEntry CreateStringEntry(uint id, IW3StringItem item)
    {
        // The entry holds the id and the current text of the item
        return new W3StringEntry
        {
            Id = id,
            Value = item.Text
        };
    }

    /// <summary>
    ///     Creates a key entry from an item.
    /// </summary>
    /// <param name="id">The id of the entry.</param>
    /// <param name="item">The item to create the entry from.</param>
    /// <returns>The created entry.</returns>
    private static W3KeyEntry CreateKeyEntry(uint id, IW3StringItem item)
    {
        return new W3KeyEntry
        {
            Id = id,
            // The key is carried as hexadecimal text, and a cleared key means the hash is zero
            KeyHash = string.IsNullOrWhiteSpace(item.KeyHex)
                ? 0
                : uint.Parse(item.KeyHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
        };
    }

    /// <summary>
    ///     Checks whether the items hold duplicate string ids and logs each conflicting id.
    /// </summary>
    /// <param name="items">The items to check.</param>
    /// <returns>True when two items share a string id.</returns>
    private static bool HasDuplicateStrIds(IReadOnlyList<IW3StringItem> items)
    {
        var found = false;
        // Group the items by string id and log every group that holds more than one item
        foreach (var group in items.GroupBy(x => x.StrId).Where(g => g.Count() > 1))
        {
            found = true;
            Log.Error("The container has multiple items with string ID {StringId}", group.Key);
        }

        return found;
    }

    /// <summary>
    ///     Resolves the key of an item, from its name when it has one and otherwise from its hash.
    /// </summary>
    /// <param name="item">The item to resolve the key for.</param>
    private static void ResolveKey(IW3StringItem item)
    {
        // A key name wins over a carried hash, since its hash can always be recomputed
        if (!string.IsNullOrWhiteSpace(item.KeyName))
            ResolveKeyFromName(item);
        else
            ResolveKeyFromHash(item);
    }

    /// <summary>
    ///     Resolves the key of an item from its key name.
    /// </summary>
    /// <param name="item">The item to resolve the key for.</param>
    private static void ResolveKeyFromName(IW3StringItem item)
    {
        var named = LocalizationKeyHash.Of(item.KeyName); // The hash the key name stands for
        WarnIfPreExistingKeyHashInconsistent(item, named.Hash); // Warn when a carried hash disagrees
        SetKeyHexFromHash(item, named.Hash); // The name is the key the item is written with
    }

    /// <summary>
    ///     Warns when an item carries both a key name and an inconsistent key hash.
    /// </summary>
    /// <param name="item">The item to check.</param>
    /// <param name="named">The hash of the key name.</param>
    private static void WarnIfPreExistingKeyHashInconsistent(IW3StringItem item, uint named)
    {
        // Only an item that carries a hash can disagree with its key name
        if (!string.IsNullOrWhiteSpace(item.KeyHex)) WarnIfKeyHashInconsistent(item, named);
    }

    /// <summary>
    ///     Warns that the carried key hash does not match the hash of the key name.
    /// </summary>
    /// <param name="item">The item to check.</param>
    /// <param name="named">The hash of the key name.</param>
    private static void WarnIfKeyHashInconsistent(IW3StringItem item, uint named)
    {
        // The carried hash is logged next to the hash the key name produces
        LogInconsistentKeyHash(item, named, GetCarriedKeyHash(item));
    }

    /// <summary>
    ///     Gets the key hash an item carries, when it is a valid 32-bit hexadecimal number.
    /// </summary>
    /// <param name="item">The item to read the key hash from.</param>
    /// <returns>The key hash, or null when none is carried.</returns>
    private static uint? GetCarriedKeyHash(IW3StringItem item)
    {
        // Text that is not a valid hash counts as no hash carried
        return TryParseKeyHash(item.KeyHex, out var hash) ? hash : null;
    }

    /// <summary>
    ///     Parses a key hash carried as hexadecimal text.
    /// </summary>
    /// <param name="keyHex">The hexadecimal text to parse.</param>
    /// <param name="hash">The parsed key hash, or zero when the text is not one.</param>
    /// <returns>True when the text is a valid 32-bit hexadecimal number.</returns>
    private static bool TryParseKeyHash(string? keyHex, out uint hash)
    {
        // Hexadecimal text is parsed with the invariant culture
        return uint.TryParse(keyHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out hash);
    }

    /// <summary>
    ///     Logs a warning when an item carries a key hash that disagrees with its key name.
    /// </summary>
    /// <param name="item">The item to check.</param>
    /// <param name="named">The hash of the key name.</param>
    /// <param name="carried">The key hash the item carries, or null when none is carried.</param>
    private static void LogInconsistentKeyHash(IW3StringItem item, uint named, uint? carried)
    {
        // Warn when the carried hash is not zero and differs from the hash the key name produces
        if (carried != 0 && carried != named)
            Log.Warning(
                "String ID {StringId} carries the key hash {KeyHash}, but its key name {KeyName} hashes to 0x{Named:X8}, so the name is the key it is written with",
                item.StrId, item.KeyHex, item.KeyName, named);
    }

    /// <summary>
    ///     Resolves the key of an item from the hash it carries.
    /// </summary>
    /// <param name="item">The item to resolve the key for.</param>
    private static void ResolveKeyFromHash(IW3StringItem item)
    {
        if (string.IsNullOrWhiteSpace(item.KeyHex))
        {
            item.KeyHex = string.Empty; // No hash carried, so the item has no key
            return;
        }

        if (TryParseKeyHash(item.KeyHex, out var carried))
        {
            SetKeyHexFromHash(item, carried); // A valid hash is normalized to eight uppercase digits
            return;
        }

        // Hexadecimal text that does not parse is dropped with a warning
        Log.Warning(
            "String ID {StringId} carries the key hash {KeyHash}, which is not a 32-bit hexadecimal number, so it is not the key the item is written with",
            item.StrId, item.KeyHex);
        item.KeyHex = string.Empty;
    }

    /// <summary>
    ///     Sets the key hash of an item to the given hash.
    /// </summary>
    /// <param name="item">The item to set the key hash for.</param>
    /// <param name="hash">The hash to set the key hash to.</param>
    private static void SetKeyHexFromHash(IW3StringItem item, uint hash)
    {
        // A zero hash means no key, which is carried as an empty string
        item.KeyHex = hash != 0
            ? hash.ToString("X8", CultureInfo.InvariantCulture)
            : string.Empty;
    }
}