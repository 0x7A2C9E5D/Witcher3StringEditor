using Witcher3StringEditor.Contracts.Glossaries;

namespace Witcher3StringEditor.Translators;

/// <summary>
///     A service that provides dynamic glossary functionality.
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
    ///     The currently selected glossary.
    /// </summary>
    GlossaryInfo? CurrentDictionary { get; }

    /// <summary>
    ///     Binds the service to the specified glossary.
    /// </summary>
    Task Bind(GlossaryInfo glossary);

    /// <summary>
    ///     Replaces the specified text with the corresponding translation.
    /// </summary>
    string Replace(string text);
}