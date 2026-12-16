using System.Globalization;
using GTranslate.Translators;
using Witcher3StringEditor.Contracts.Dictionaries;

namespace Witcher3StringEditor.Contracts.Translators;

/// <summary>
///     A translator that can apply a term glossary while translating.
/// </summary>
public interface IGlossaryTranslator : ITranslator
{
    /// <summary>
    ///     Determines whether glossary replacement is available for the given source language.
    /// </summary>
    /// <param name="sourceLanguage">The source language of the text</param>
    /// <returns>True when glossary replacement is available, false otherwise</returns>
    bool IsGlossarySupported(CultureInfo sourceLanguage);

    /// <summary>
    ///     Finds glossaries for the given target language.
    /// </summary>
    /// <param name="targetLanguage">The target language to match</param>
    /// <returns>The matching glossaries</returns>
    IEnumerable<DictionaryInfo> FindGlossaries(CultureInfo? targetLanguage);

    /// <summary>
    ///     Selects the glossary to apply to subsequent translations.
    /// </summary>
    /// <param name="glossary">The glossary to use</param>
    /// <returns>A task representing the asynchronous bind operation</returns>
    Task UseGlossaryAsync(DictionaryInfo glossary);

    /// <summary>
    ///     Disables glossary replacement for subsequent translations.
    /// </summary>
    void ClearGlossary();
}
