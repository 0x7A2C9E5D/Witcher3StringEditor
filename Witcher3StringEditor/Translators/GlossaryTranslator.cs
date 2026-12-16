using System.Globalization;
using GTranslate;
using GTranslate.Results;
using Witcher3StringEditor.Contracts.Dictionaries;
using Witcher3StringEditor.Contracts.Translators;

namespace Witcher3StringEditor.Translators;

/// <summary>
///     Base class for translators that support glossaries.
/// </summary>
/// <remarks>
///     The base class makes no assumption about how a glossary is stored or applied: a local dictionary service,
///     a cloud glossary API, or another mechanism may be used by a concrete implementation.
/// </remarks>
internal abstract class GlossaryTranslator : IGlossaryTranslator
{
    /// <inheritdoc />
    public abstract string Name { get; }

    /// <inheritdoc />
    public abstract Task<ITranslationResult> TranslateAsync(
        string text, string toLanguage, string? fromLanguage = null);

    /// <inheritdoc />
    public abstract Task<ITranslationResult> TranslateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null);

    /// <inheritdoc />
    public abstract Task<ITransliterationResult> TransliterateAsync(
        string text, string toLanguage, string? fromLanguage = null);

    /// <inheritdoc />
    public abstract Task<ITransliterationResult> TransliterateAsync(
        string text, ILanguage toLanguage, ILanguage? fromLanguage = null);

    /// <inheritdoc />
    public abstract Task<ILanguage> DetectLanguageAsync(string text);

    /// <inheritdoc />
    public abstract bool IsLanguageSupported(string language);

    /// <inheritdoc />
    public abstract bool IsLanguageSupported(ILanguage language);

    /// <inheritdoc />
    public bool IsGlossarySupported(CultureInfo sourceLanguage)
    {
        ArgumentNullException.ThrowIfNull(sourceLanguage);
        return SupportsGlossary(sourceLanguage);
    }

    /// <summary>
    ///     Determines whether the concrete translator supports glossaries for the given source language.
    /// </summary>
    /// <param name="sourceLanguage">The validated source language</param>
    /// <returns>True when glossary support is available, false otherwise</returns>
    protected abstract bool SupportsGlossary(CultureInfo sourceLanguage);

    /// <inheritdoc />
    public abstract IEnumerable<DictionaryInfo> FindGlossaries(CultureInfo? targetLanguage);

    /// <inheritdoc />
    public abstract Task UseGlossaryAsync(DictionaryInfo glossary);

    /// <inheritdoc />
    public void ClearGlossary()
    {
        OnGlossaryCleared();
    }

    /// <summary>
    ///     Clears the selected glossary in the concrete implementation.
    /// </summary>
    protected abstract void OnGlossaryCleared();
}
