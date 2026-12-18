using System.Globalization;
using GTranslate.Translators;
using Witcher3StringEditor.Contracts.Glossaries;

namespace Witcher3StringEditor.Contracts.Translators;

/// <summary>
///     A translator that exposes glossary support to callers.
/// </summary>
/// <remarks>
///     A glossary is a user-facing translation aid. How it is stored and applied is an implementation detail:
///     the Microsoft implementation uses local glossaries and its dynamic dictionary markup, while a cloud
///     provider may use a provider-level glossary resource instead.
/// </remarks>
public interface IGlossaryTranslator : ITranslator
{
    /// <summary>
    ///     Determines whether glossary support is available for the given source language.
    /// </summary>
    /// <param name="sourceLanguage">The source language of the text</param>
    /// <returns>True when glossary support is available, false otherwise</returns>
    bool IsGlossarySupported(CultureInfo sourceLanguage);

    /// <summary>
    ///     Loads the glossaries that <see cref="FindGlossaries" /> can offer.
    /// </summary>
    /// <returns>A task that completes when the glossaries are ready.</returns>
    Task InitializeGlossariesAsync();

    /// <summary>
    ///     Finds glossaries available for the given target language.
    /// </summary>
    /// <param name="targetLanguage">The target language to match</param>
    /// <returns>The available glossaries</returns>
    IEnumerable<GlossaryInfo> FindGlossaries(CultureInfo? targetLanguage);

    /// <summary>
    ///     Selects the glossary to use for subsequent translations.
    /// </summary>
    /// <param name="glossary">The glossary to use</param>
    /// <returns>A task representing the asynchronous selection operation</returns>
    Task UseGlossaryAsync(GlossaryInfo glossary);

    /// <summary>
    ///     Disables glossary replacement for subsequent translations.
    /// </summary>
    void ClearGlossary();
}