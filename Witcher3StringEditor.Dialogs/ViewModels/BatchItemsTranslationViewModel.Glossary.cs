using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Serilog;
using Syncfusion.Data.Extensions;
using Witcher3StringEditor.Contracts.Dictionaries;
using Witcher3StringEditor.Contracts.Translators;
using Witcher3StringEditor.Locales;

namespace Witcher3StringEditor.Dialogs.ViewModels;

public sealed partial class BatchItemsTranslationViewModel
{
    private readonly IGlossaryTranslator? glossaryTranslator;

    /// <summary>
    ///     Gets or sets a value indicating whether glossary support is available for the current languages
    /// </summary>
    [ObservableProperty]
    public partial bool IsDictionarySupported { get; set; }

    /// <summary>
    ///     Gets or sets the selected glossary
    /// </summary>
    [ObservableProperty]
    public partial DictionaryInfo? SelectedDictionary { get; set; }

    /// <summary>
    ///     Gets the available glossaries
    /// </summary>
    public ObservableCollection<DictionaryInfo> Dictionaries { get; } = [];

    private DictionaryInfo NoneDictionary { get; } = new(
        string.Empty,
        Strings.NoDictionary,
        string.Empty,
        CultureInfo.GetCultureInfo("en"),
        CultureInfo.GetCultureInfo("en"),
        0);

    /// <summary>
    ///     Handles translation language changes raised by the base view model.
    /// </summary>
    private void OnTranslationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FormLanguage) or nameof(ToLanguage))
            UpdateDictionaryAvailability();
    }

    /// <summary>
    ///     Applies the currently selected glossary to the translator before translating.
    /// </summary>
    private async Task BindSelectedGlossaryAsync()
    {
        if (glossaryTranslator is null || SelectedDictionary is null) return;
        if (!IsDictionarySupported || SelectedDictionary == NoneDictionary)
        {
            glossaryTranslator.ClearGlossary();
            return;
        }

        await glossaryTranslator.UseGlossaryAsync(SelectedDictionary).ConfigureAwait(false);
    }

    /// <summary>
    ///     Checks whether glossary support is available for the current source language.
    /// </summary>
    private bool IsDictionaryAvailable()
    {
        var sourceLanguage = CultureInfo.GetCultureInfo(FormLanguage.ISO6391);
        return glossaryTranslator?.IsGlossarySupported(sourceLanguage) == true;
    }

    /// <summary>
    ///     Updates glossary availability and reloads the available glossaries.
    /// </summary>
    private void UpdateDictionaryAvailability()
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (glossaryTranslator is null || ToLanguage is null) return;
        IsDictionarySupported = IsDictionaryAvailable();
        if (!IsDictionarySupported) return;
        LoadDictionaries();
    }

    /// <summary>
    ///     Loads glossaries for the current target language.
    /// </summary>
    private void LoadDictionaries()
    {
        ResetDictionaries();
        var targetLanguage = CultureInfo.GetCultureInfo(ToLanguage.ISO6391);
        var matchingDictionaries = glossaryTranslator!.FindGlossaries(targetLanguage).ToArray();
        AddMatchingDictionaries(matchingDictionaries);

        Log.Information(
            "Dictionary availability has been updated. Is supported: {IsSupported}. Found {Count} matching dictionaries for target language: {W3Language}",
            IsDictionarySupported, matchingDictionaries.Length, ToLanguage.Name);
    }

    /// <summary>
    ///     Initializes the glossary collection with the "None" entry.
    /// </summary>
    private void ResetDictionaries()
    {
        Dictionaries.Clear();
        Dictionaries.Add(NoneDictionary);
        SelectedDictionary = NoneDictionary;
    }

    /// <summary>
    ///     Adds matching glossaries to the collection.
    /// </summary>
    private void AddMatchingDictionaries(DictionaryInfo[] matchingDictionaries)
    {
        matchingDictionaries.ForEach(x => Dictionaries.Add(x));
    }
}