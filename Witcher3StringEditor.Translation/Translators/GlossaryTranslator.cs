using System.Globalization;
using GTranslate;
using GTranslate.Results;
using GTranslate.Translators;
using Witcher3StringEditor.Glossaries;

namespace Witcher3StringEditor.Translators;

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

/// <summary>
///     Base class for translators that support glossaries.
/// </summary>
/// <remarks>
///     The base class makes no assumption about how a glossary is stored or applied: a local glossary service,
///     a cloud glossary API, or another mechanism may be used by a concrete implementation.
/// </remarks>
public abstract class GlossaryTranslator : IGlossaryTranslator
{
    /// <summary>
    ///     Gets the display name of the translator
    /// </summary>
    public abstract string Name { get; }

    /// <summary>
    ///     Translates the specified text into the target language
    /// </summary>
    /// <param name="text">The text to translate</param>
    /// <param name="toLanguage">The target language code</param>
    /// <param name="fromLanguage">The optional source language code</param>
    /// <returns>A task that represents the asynchronous translation operation</returns>
    public abstract Task<ITranslationResult> TranslateAsync(
        string text, string toLanguage, string? fromLanguage = null);

    /// <summary>
    ///     Translates the specified text into the target language
    /// </summary>
    /// <param name="text">The text to translate</param>
    /// <param name="toLanguage">The target language</param>
    /// <param name="fromLanguage">The optional source language</param>
    /// <returns>A task that represents the asynchronous translation operation</returns>
    public abstract Task<ITranslationResult> TranslateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null);

    /// <summary>
    ///     Transliterates the specified text into the target language
    /// </summary>
    /// <param name="text">The text to transliterate</param>
    /// <param name="toLanguage">The target language code</param>
    /// <param name="fromLanguage">The optional source language code</param>
    /// <returns>A task that represents the asynchronous transliteration operation</returns>
    public abstract Task<ITransliterationResult> TransliterateAsync(
        string text, string toLanguage, string? fromLanguage = null);

    /// <summary>
    ///     Transliterates the specified text into the target language
    /// </summary>
    /// <param name="text">The text to transliterate</param>
    /// <param name="toLanguage">The target language</param>
    /// <param name="fromLanguage">The optional source language</param>
    /// <returns>A task that represents the asynchronous transliteration operation</returns>
    public abstract Task<ITransliterationResult> TransliterateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null);

    /// <summary>
    ///     Detects the language of the specified text
    /// </summary>
    /// <param name="text">The text whose language is to be detected</param>
    /// <returns>A task that resolves to the detected language</returns>
    public abstract Task<ILanguage> DetectLanguageAsync(string text);

    /// <summary>
    ///     Determines whether the translator supports the specified language
    /// </summary>
    /// <param name="language">The language code to check</param>
    /// <returns>True when the language is supported, false otherwise</returns>
    public abstract bool IsLanguageSupported(string language);

    /// <summary>
    ///     Determines whether the translator supports the specified language
    /// </summary>
    /// <param name="language">The language to check</param>
    /// <returns>True when the language is supported, false otherwise</returns>
    public abstract bool IsLanguageSupported(ILanguage language);

    /// <summary>
    ///     Determines whether glossary support is available for the given source language
    /// </summary>
    /// <param name="sourceLanguage">The source language of the text</param>
    /// <returns>True when glossary support is available, false otherwise</returns>
    public bool IsGlossarySupported(CultureInfo sourceLanguage)
    {
        // Validate the argument before delegating to the translator-specific check
        ArgumentNullException.ThrowIfNull(sourceLanguage);
        return SupportsGlossary(sourceLanguage);
    }

    /// <summary>
    ///     Loads the glossaries that <see cref="FindGlossaries" /> can offer
    /// </summary>
    /// <returns>A task that completes when the glossaries are ready</returns>
    public abstract Task InitializeGlossariesAsync();

    /// <summary>
    ///     Finds glossaries available for the given target language
    /// </summary>
    /// <param name="targetLanguage">The target language to match</param>
    /// <returns>The available glossaries</returns>
    public abstract IEnumerable<GlossaryInfo> FindGlossaries(CultureInfo? targetLanguage);

    /// <summary>
    ///     Selects the glossary to use for subsequent translations
    /// </summary>
    /// <param name="glossary">The glossary to use</param>
    /// <returns>A task that represents the asynchronous selection operation</returns>
    public abstract Task UseGlossaryAsync(GlossaryInfo glossary);

    /// <summary>
    ///     Disables glossary replacement for subsequent translations
    /// </summary>
    public void ClearGlossary()
    {
        // Let the concrete translator release whatever glossary it currently holds
        OnGlossaryCleared();
    }

    /// <summary>
    ///     Determines whether the concrete translator supports glossaries for the given source language.
    /// </summary>
    /// <param name="sourceLanguage">The validated source language</param>
    /// <returns>True when glossary support is available, false otherwise</returns>
    protected abstract bool SupportsGlossary(CultureInfo sourceLanguage);

    /// <summary>
    ///     Clears the selected glossary in the concrete implementation.
    /// </summary>
    protected abstract void OnGlossaryCleared();
}