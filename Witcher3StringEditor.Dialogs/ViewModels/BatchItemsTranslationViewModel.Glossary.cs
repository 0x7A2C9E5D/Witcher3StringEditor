using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Serilog;
using Syncfusion.Data.Extensions;
using Witcher3StringEditor.Contracts.Glossaries;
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
    public partial bool IsGlossarySupported { get; set; }

    /// <summary>
    ///     Gets or sets the selected glossary
    /// </summary>
    [ObservableProperty]
    public partial GlossaryInfo? SelectedGlossary { get; set; }

    /// <summary>
    ///     Gets the available glossaries
    /// </summary>
    public ObservableCollection<GlossaryInfo> Glossaries { get; } = [];

    private GlossaryInfo NoneGlossary { get; } = new(
        string.Empty,
        Strings.NoDictionary,
        string.Empty,
        CultureInfo.GetCultureInfo("en"),
        CultureInfo.GetCultureInfo("en"),
        0);

    /// <summary>
    ///     Keeps glossary support in sync with the source and target languages.
    /// </summary>
    private async void OnTranslationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        try
        {
            // Only a change of the source or target language affects which glossaries apply
            if (e.PropertyName is nameof(FormLanguage) or nameof(ToLanguage))
                await UpdateGlossaryAvailabilityAsync();
        }
        catch (Exception ex)
        {
            // Property change handlers cannot propagate exceptions, so failures are only logged
            Log.Error(ex, "Failed to update the glossary availability on translation property change");
        }
    }

    /// <summary>
    ///     Applies the currently selected glossary before translating.
    /// </summary>
    private async Task UseSelectedGlossaryAsync()
    {
        if (glossaryTranslator is null) return;

        // A cleared selection reads as null while the list is reloaded, and it means no dictionary
        // just like the "none" entry: the previously used glossary must not stay enabled.
        if (SelectedGlossary is null || !IsGlossarySupported || SelectedGlossary == NoneGlossary)
        {
            glossaryTranslator.ClearGlossary();
            return;
        }

        await glossaryTranslator.UseGlossaryAsync(SelectedGlossary).ConfigureAwait(false);
    }

    /// <summary>
    ///     Updates glossary availability and reloads the available glossaries.
    /// </summary>
    private async Task UpdateGlossaryAvailabilityAsync()
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (glossaryTranslator is null || ToLanguage is null) return;

        try
        {
            await glossaryTranslator.InitializeGlossariesAsync(); // Wait for the glossary directory

            var sourceLanguage = CultureInfo.GetCultureInfo(FormLanguage.ISO6391);
            IsGlossarySupported = glossaryTranslator.IsGlossarySupported(sourceLanguage);
            if (!IsGlossarySupported) return;

            LoadGlossaries();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to update the glossary availability");
        }
    }

    /// <summary>
    ///     Loads glossaries matching the current target language.
    /// </summary>
    private void LoadGlossaries()
    {
        var previous = SelectedGlossary;
        ResetGlossaries();
        var targetLanguage = CultureInfo.GetCultureInfo(ToLanguage.ISO6391);
        var matchingGlossaries = glossaryTranslator!.FindGlossaries(targetLanguage).ToArray();
        AddMatchingGlossaries(matchingGlossaries);

        // Keep the choice across a language change while the glossary still matches the target language.
        if (previous is not null && previous != NoneGlossary)
            SelectedGlossary = Glossaries.FirstOrDefault(x =>
                string.Equals(x.Path, previous.Path, StringComparison.OrdinalIgnoreCase)) ?? NoneGlossary;

        Log.Information(
            "Glossary availability has been updated. Is supported: {IsSupported}. Found {Count} matching glossaries for target language: {W3Language}",
            IsGlossarySupported, matchingGlossaries.Length, ToLanguage.Name);
    }

    /// <summary>
    ///     Initializes the glossary collection with the "None" entry.
    /// </summary>
    private void ResetGlossaries()
    {
        // Start the list over with only the "none" entry selected
        Glossaries.Clear();
        Glossaries.Add(NoneGlossary);
        SelectedGlossary = NoneGlossary;
    }

    /// <summary>
    ///     Adds matching glossaries to the collection.
    /// </summary>
    private void AddMatchingGlossaries(GlossaryInfo[] matchingGlossaries)
    {
        // Append every glossary that matches the current target language
        matchingGlossaries.ForEach(x => Glossaries.Add(x));
    }
}