using System.Globalization;
using GTranslate;
using GTranslate.Results;
using GTranslate.Translators;
using Witcher3StringEditor.Contracts.Glossaries;

namespace Witcher3StringEditor.Translators;

/// <summary>
///     A Microsoft translator that supports glossaries through the local dynamic glossary mechanism.
/// </summary>
/// <remarks>
///     The dynamic glossary is an implementation detail: local glossary entries are converted into the
///     Microsoft-specific markup before the text is sent to the translator.
/// </remarks>
/// <param name="microsoftTranslator">The translator that performs the actual translation</param>
/// <param name="glossaryService">The service that reads and manages local glossary files</param>
/// <param name="dynamicDictionaryReplacer">The service that applies Microsoft dynamic dictionary markup</param>
public sealed class MicrosoftGlossaryTranslator(
    MicrosoftTranslator microsoftTranslator,
    IGlossaryService glossaryService,
    IDynamicDictionaryReplacer dynamicDictionaryReplacer) : GlossaryTranslator, IDisposable
{
    private bool glossaryEnabled; // Indicates whether glossary replacement is enabled for subsequent translations

    /// <summary>
    ///     Gets the underlying Microsoft translator through the shared <see cref="ITranslator" /> interface
    /// </summary>
    private ITranslator Translator =>
        microsoftTranslator; // Expose the concrete translator through the shared interface

    /// <summary>
    ///     Gets the display name of the Microsoft translator
    /// </summary>
    public override string Name => Translator.Name; // Use the wrapped translator's display name

    /// <summary>
    ///     Releases the underlying Microsoft translator
    /// </summary>
    public void Dispose()
    {
        // Release the resources held by the wrapped Microsoft translator
        microsoftTranslator.Dispose();
    }

    /// <summary>
    ///     Translates the specified text, applying the selected glossary when available
    /// </summary>
    /// <param name="text">The text to translate</param>
    /// <param name="toLanguage">The target language code</param>
    /// <param name="fromLanguage">The optional source language code</param>
    /// <returns>A task that represents the asynchronous translation operation</returns>
    public override Task<ITranslationResult> TranslateAsync(
        string text, string toLanguage, string? fromLanguage = null)
    {
        // Wrap glossary terms in dictionary markup before sending the text to the translator
        return Translator.TranslateAsync(ApplyGlossary(text), toLanguage, fromLanguage);
    }

    /// <summary>
    ///     Translates the specified text into the target language, applying the selected glossary when available
    /// </summary>
    /// <param name="text">The text to translate</param>
    /// <param name="toLanguage">The target language</param>
    /// <param name="fromLanguage">The optional source language</param>
    /// <returns>A task that represents the asynchronous translation operation</returns>
    public override Task<ITranslationResult> TranslateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null)
    {
        // Wrap glossary terms in dictionary markup before sending the text to the translator
        return Translator.TranslateAsync(ApplyGlossary(text), toLanguage, fromLanguage);
    }

    /// <summary>
    ///     Transliterates the specified text into the target language
    /// </summary>
    /// <param name="text">The text to transliterate</param>
    /// <param name="toLanguage">The target language code</param>
    /// <param name="fromLanguage">The optional source language code</param>
    /// <returns>A task that represents the asynchronous transliteration operation</returns>
    public override Task<ITransliterationResult> TransliterateAsync(
        string text, string toLanguage, string? fromLanguage = null)
    {
        // Transliteration is delegated unchanged because it does not use glossary replacement
        return Translator.TransliterateAsync(text, toLanguage, fromLanguage);
    }

    /// <summary>
    ///     Transliterates the specified text into the target language
    /// </summary>
    /// <param name="text">The text to transliterate</param>
    /// <param name="toLanguage">The target language</param>
    /// <param name="fromLanguage">The optional source language</param>
    /// <returns>A task that represents the asynchronous transliteration operation</returns>
    public override Task<ITransliterationResult> TransliterateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null)
    {
        // Transliteration is delegated unchanged because it does not use glossary replacement
        return Translator.TransliterateAsync(text, toLanguage, fromLanguage);
    }

    /// <summary>
    ///     Detects the language of the specified text
    /// </summary>
    /// <param name="text">The text whose language is to be detected</param>
    /// <returns>A task that resolves to the detected language</returns>
    public override Task<ILanguage> DetectLanguageAsync(string text)
    {
        // Delegate language detection to the wrapped Microsoft translator
        return Translator.DetectLanguageAsync(text);
    }

    /// <summary>
    ///     Determines whether the Microsoft translator supports the specified language
    /// </summary>
    /// <param name="language">The language code to check</param>
    /// <returns>True when the language is supported, false otherwise</returns>
    public override bool IsLanguageSupported(string language)
    {
        // Delegate the capability check to the wrapped Microsoft translator
        return Translator.IsLanguageSupported(language);
    }

    /// <summary>
    ///     Determines whether the Microsoft translator supports the specified language
    /// </summary>
    /// <param name="language">The language to check</param>
    /// <returns>True when the language is supported, false otherwise</returns>
    public override bool IsLanguageSupported(ILanguage language)
    {
        // Delegate the capability check to the wrapped Microsoft translator
        return Translator.IsLanguageSupported(language);
    }

    /// <summary>
    ///     Determines whether the Microsoft implementation supports glossaries for the given source language
    /// </summary>
    /// <param name="sourceLanguage">The validated source language</param>
    /// <returns>True when the source language is English, false otherwise</returns>
    protected override bool SupportsGlossary(CultureInfo sourceLanguage)
    {
        // Dynamic dictionary markup is only supported when the source language is English
        var englishName = CultureInfo.GetCultureInfo("en").Name;
        return sourceLanguage.Name == englishName || sourceLanguage.Parent.Name == englishName;
    }

    /// <summary>
    ///     Loads the glossaries offered by the glossary service
    /// </summary>
    /// <returns>A task that completes when the glossaries are ready</returns>
    public override Task InitializeGlossariesAsync()
    {
        // Delegate glossary loading to the local glossary service
        return glossaryService.InitializeAsync();
    }

    /// <summary>
    ///     Finds glossaries available for the given target language
    /// </summary>
    /// <param name="targetLanguage">The target language to match</param>
    /// <returns>The available glossaries</returns>
    public override IEnumerable<GlossaryInfo> FindGlossaries(CultureInfo? targetLanguage)
    {
        // Delegate glossary lookup to the local glossary service
        return glossaryService.Find(targetLanguage);
    }

    /// <summary>
    ///     Binds the selected glossary to the dynamic dictionary replacer and enables it when binding succeeds
    /// </summary>
    /// <param name="glossary">The glossary to use</param>
    /// <returns>A task that represents the asynchronous selection operation</returns>
    public override async Task UseGlossaryAsync(GlossaryInfo glossary)
    {
        // The replacer decides whether the entries have to be read again, because the glossary file
        // may have been replaced since it was last selected.
        await dynamicDictionaryReplacer.Bind(glossary).ConfigureAwait(false);

        glossaryEnabled = dynamicDictionaryReplacer.IsReady;
    }

    /// <summary>
    ///     Disables glossary replacement for subsequent translations
    /// </summary>
    protected override void OnGlossaryCleared()
    {
        // Stop applying glossary markup to subsequent translations
        glossaryEnabled = false;
    }

    /// <summary>
    ///     Applies the selected glossary to the text using Microsoft dynamic dictionary markup
    /// </summary>
    /// <param name="text">The text to process</param>
    /// <returns>The marked-up text when glossary replacement is active, otherwise the original text</returns>
    private string ApplyGlossary(string text)
    {
        // Apply dictionary markup only when a glossary is enabled and the replacer is ready
        return glossaryEnabled && dynamicDictionaryReplacer.IsReady
            ? dynamicDictionaryReplacer.Replace(text)
            : text;
    }
}