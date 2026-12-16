using Witcher3StringEditor.Contracts.Dictionaries;

namespace Witcher3StringEditor.Translators;

/// <summary>
///     A service that provides dynamic dictionary functionality.
/// </summary>
/// <remarks>
///     The replacement syntax is specific to Microsoft Translator. This service is an implementation detail of
///     glossary support, not the glossary contract itself.
/// </remarks>
internal interface IDynamicDictionaryReplacer
{
    /// <summary>
    ///     Indicates whether the service is ready to use.
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    ///     The currently selected dictionary.
    /// </summary>
    DictionaryInfo? CurrentDictionary { get; }

    /// <summary>
    ///     Binds the service to the specified dictionary.
    /// </summary>
    Task Bind(DictionaryInfo dictionary);

    /// <summary>
    ///     Replaces the specified text with the corresponding translation.
    /// </summary>
    string Replace(string text);
}