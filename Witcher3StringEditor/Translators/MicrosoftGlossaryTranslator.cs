using System.Globalization;
using GTranslate;
using GTranslate.Results;
using GTranslate.Translators;
using Witcher3StringEditor.Contracts.Dictionaries;

namespace Witcher3StringEditor.Translators;

/// <summary>
///     A Microsoft translator that supports glossaries through the local dynamic dictionary mechanism.
/// </summary>
/// <remarks>
///     The dynamic dictionary is an implementation detail: local dictionary entries are converted into the
///     Microsoft-specific markup before the text is sent to the translator.
/// </remarks>
/// <param name="microsoftTranslator">The translator that performs the actual translation</param>
/// <param name="dictionaryService">The service that reads and manages local dictionary files</param>
/// <param name="dynamicDictionaryReplacer">The service that applies Microsoft dynamic dictionary markup</param>
internal sealed class MicrosoftGlossaryTranslator(
    MicrosoftTranslator microsoftTranslator,
    IDictionaryService dictionaryService,
    IDynamicDictionaryReplacer dynamicDictionaryReplacer) : GlossaryTranslator, IDisposable
{
    private ITranslator Translator => microsoftTranslator;

    private bool glossaryEnabled;

    /// <inheritdoc />
    public override string Name => Translator.Name;

    /// <inheritdoc />
    public override Task<ITranslationResult> TranslateAsync(
        string text, string toLanguage, string? fromLanguage = null)
    {
        return Translator.TranslateAsync(ApplyGlossary(text), toLanguage, fromLanguage);
    }

    /// <inheritdoc />
    public override Task<ITranslationResult> TranslateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null)
    {
        return Translator.TranslateAsync(ApplyGlossary(text), toLanguage, fromLanguage);
    }

    /// <inheritdoc />
    public override Task<ITransliterationResult> TransliterateAsync(
        string text, string toLanguage, string? fromLanguage = null)
    {
        return Translator.TransliterateAsync(text, toLanguage, fromLanguage);
    }

    /// <inheritdoc />
    public override Task<ITransliterationResult> TransliterateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null)
    {
        return Translator.TransliterateAsync(text, toLanguage, fromLanguage);
    }

    /// <inheritdoc />
    public override Task<ILanguage> DetectLanguageAsync(string text)
    {
        return Translator.DetectLanguageAsync(text);
    }

    /// <inheritdoc />
    public override bool IsLanguageSupported(string language)
    {
        return Translator.IsLanguageSupported(language);
    }

    /// <inheritdoc />
    public override bool IsLanguageSupported(ILanguage language)
    {
        return Translator.IsLanguageSupported(language);
    }

    /// <inheritdoc />
    protected override bool SupportsGlossary(CultureInfo sourceLanguage)
    {
        var englishName = CultureInfo.GetCultureInfo("en").Name;
        return sourceLanguage.Name == englishName || sourceLanguage.Parent.Name == englishName;
    }

    /// <inheritdoc />
    public override IEnumerable<DictionaryInfo> FindGlossaries(CultureInfo? targetLanguage)
    {
        return dictionaryService.Find(targetLanguage);
    }

    /// <inheritdoc />
    public override async Task UseGlossaryAsync(DictionaryInfo glossary)
    {
        if (!dynamicDictionaryReplacer.IsReady || dynamicDictionaryReplacer.CurrentDictionary != glossary)
            await dynamicDictionaryReplacer.Bind(glossary).ConfigureAwait(false);

        glossaryEnabled = dynamicDictionaryReplacer.IsReady;
    }

    /// <inheritdoc />
    protected override void OnGlossaryCleared()
    {
        glossaryEnabled = false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        microsoftTranslator.Dispose();
    }

    private string ApplyGlossary(string text)
    {
        return glossaryEnabled && dynamicDictionaryReplacer.IsReady
            ? dynamicDictionaryReplacer.Replace(text)
            : text;
    }
}
