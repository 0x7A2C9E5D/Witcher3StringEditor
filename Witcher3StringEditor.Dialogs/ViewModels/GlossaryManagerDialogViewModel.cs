using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HanumanInstitute.MvvmDialogs;
using HanumanInstitute.MvvmDialogs.FrameworkDialogs;
using Serilog;
using Witcher3StringEditor.Contracts.Glossaries;
using Witcher3StringEditor.Dialogs.Models;
using Witcher3StringEditor.Locales;
using Witcher3StringEditor.Shared.Extensions;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     ViewModel for the glossary manager dialog window
///     Displays glossaries grouped by target language, imports new glossaries and removes existing ones
///     Implements IModalDialogViewModel to support dialog result handling
/// </summary>
public partial class GlossaryManagerDialogViewModel : ObservableObject, IModalDialogViewModel
{
    /// <summary>
    ///     The dialog service.
    /// </summary>
    private readonly IDialogService dialogService;

    /// <summary>
    ///     Provides access to the glossary management functionality used by this class.
    /// </summary>
    private readonly IGlossaryManager glossaryManager;

    /// <summary>
    ///     Provides access to the underlying glossary provider used for retrieving glossary data.
    /// </summary>
    private readonly IGlossaryProvider glossaryProvider;

    /// <summary>
    ///     The version of the current selection, used to drop the terms of a selection that is gone.
    /// </summary>
    private int glossaryTermsVersion;

    /// <summary>
    ///     Initializes a new instance of the GlossaryManagerDialogViewModel class.
    /// </summary>
    /// <param name="glossaryManager">The glossary manager used to find, import and remove glossaries</param>
    /// <param name="glossaryProvider">The glossary provider used to read the terms of a glossary</param>
    /// <param name="dialogService">The dialog service used to show file dialogs and messages</param>
    public GlossaryManagerDialogViewModel(IGlossaryManager glossaryManager,
        IGlossaryProvider glossaryProvider,
        IDialogService dialogService)
    {
        // Store the injected services
        this.dialogService = dialogService;
        this.glossaryManager = glossaryManager;
        this.glossaryProvider = glossaryProvider;

        // Load all glossaries and group them by their target language
        var found = glossaryManager.Find(null).ToList();
        var groups = found.GroupBy(x => x.TargetLanguage);
        foreach (var group in groups)
            GlossaryGroups.Add(new GlossaryGroup(group.Key, [.. group]));
        Log.Information( // Record how many glossaries and language groups were loaded
            "Glossary manager dialog opened: {Count} glossary(ies) in {GroupCount} language group(s)",
            found.Count, GlossaryGroups.Count);
    }

    /// <summary>
    ///     The glossary terms.
    /// </summary>
    [ObservableProperty]
    public partial Dictionary<string, string>? GlossaryTerms { get; set; }

    /// <summary>
    ///     The selected glossary.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveGlossaryCommand))]
    public partial GlossaryInfo? SelectedGlossary { get; set; }

    /// <summary>
    ///     Groups of glossaries.
    /// </summary>
    public ObservableCollection<GlossaryGroup> GlossaryGroups { get; } = [];

    /// <summary>
    ///     Dialog result.
    /// </summary>
    public bool? DialogResult => true;

    /// <summary>
    ///     Loads the terms of the selected glossary.
    /// </summary>
    /// <param name="value">The selected glossary, or <c>null</c> when the selection was cleared.</param>
    partial void OnSelectedGlossaryChanged(GlossaryInfo? value)
    {
        // Bump the version so the terms of an older selection are dropped when they arrive late
        var version = ++glossaryTermsVersion;
        _ = LoadGlossaryTermsAsync(value, version); // Fire and forget; the version guards against stale results
    }

    /// <summary>
    ///     Reads the terms of a glossary and shows them when the selection did not change meanwhile.
    /// </summary>
    /// <param name="glossary">The glossary whose terms are read.</param>
    /// <param name="version">The selection version that requested the read.</param>
    private async Task LoadGlossaryTermsAsync(GlossaryInfo? glossary, int version)
    {
        try
        {
            // Read the terms off the UI thread, an empty dictionary stands for "no selection"
            var terms = glossary is null
                ? new Dictionary<string, string>()
                : await glossaryProvider.GetEntries(glossary).ConfigureAwait(false);

            // Only publish the terms when the selection that requested them is still the current one
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                if (version == glossaryTermsVersion) GlossaryTerms = terms;
            });
        }
        catch (Exception ex)
        {
            // Log the failure and clear the terms unless the selection has moved on already
            Log.Error(ex, "Failed to load glossary terms: {Path}", glossary?.Path);
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                if (version == glossaryTermsVersion) GlossaryTerms = [];
            });
        }
    }

    /// <summary>
    ///     Adds a glossary from a file.
    /// </summary>
    [RelayCommand]
    private async Task ImportGlossary()
    {
        using var storageFile = await dialogService.ShowOpenFileDialogAsync(this, new OpenFileDialogSettings
        {
            Filters =
            [
                new FileFilter(Strings.FileFormatTextFile, ".txt")
            ]
        });

        try
        {
            if (storageFile is not null &&
                Path.GetExtension(storageFile.LocalPath) is ".txt") // If file is a text file
            {
                if (glossaryManager.ContainsDuplicate(storageFile.LocalPath) && // The import would overwrite
                    !await dialogService.MessageBoxConfirmAsync(this,
                        Strings.DictionaryOverwriteConfirmMessage,
                        Strings.DictionaryOverwriteConfirmCaption,
                        MessageBoxIcon.Warning)) return; // Ask before replacing an existing glossary

                // Try to import the glossary, if successful, regroup glossaries to reflect changes
                var glossaryInfo =
                    await glossaryManager.Import(storageFile.LocalPath);
                if (glossaryInfo is null) return;

                UpdateOrAddGlossaryToGroups(glossaryInfo);
                await dialogService.MessageBoxNotifyAsync(this, Strings.DictionaryImportedMessage,
                    Strings.DictionaryImportedCaption);
            }
        }
        catch (Exception e)
        {
            await dialogService.MessageBoxNotifyAsync(this, Strings.ImportDictionaryFailedMessage,
                Strings.ImportDictionaryFailedCaption, MessageBoxIcon.Error);
            Log.Error(e, "Error loading glossary: {Path}", storageFile?.LocalPath);
        }
    }

    /// <summary>
    ///     Updates the GlossaryGroups collection by first removing any existing entry with the same path,
    ///     then adding the new glossaryInfo to the group corresponding to its TargetW3Language.
    ///     This ensures that each file path exists only once and in the correct language group.
    /// </summary>
    /// <param name="glossaryInfo">The glossary info to add or update.</param>
    private void UpdateOrAddGlossaryToGroups(GlossaryInfo glossaryInfo)
    {
        // Step 1: Remove any existing entry with the same path from any group
        RemoveExistingEntryByPath(glossaryInfo.Path);

        // Step 2: Add the new entry to the correct target language group
        AddToTargetLanguageGroup(glossaryInfo);
    }

    /// <summary>
    ///     Removes an existing GlossaryInfo from its group if found, based on the provided file path.
    ///     Also removes the entire group if it becomes empty after removal.
    /// </summary>
    /// <param name="path">The file path of the glossary to remove.</param>
    private void RemoveExistingEntryByPath(string path)
    {
        foreach (var group in GlossaryGroups.ToList()) // Use ToList() to avoid modification during enumeration
        {
            var existingEntry =
                group.Glossaries.FirstOrDefault(d => d.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
            if (existingEntry is null) continue;
            group.Glossaries.Remove(existingEntry);

            // If the group is now empty, remove the group itself
            if (group.Glossaries.Count == 0) GlossaryGroups.Remove(group);
            break; // Path is unique, so we can exit after finding and removing the first match
        }
    }

    /// <summary>
    ///     Adds the given glossaryInfo to the group matching its TargetW3Language.
    ///     Creates a new group if no matching group exists.
    /// </summary>
    /// <param name="glossaryInfo">The glossary info to add.</param>
    private void AddToTargetLanguageGroup(GlossaryInfo glossaryInfo)
    {
        var targetGroup = GlossaryGroups.FirstOrDefault(g => Equals(g.TargetLanguage, glossaryInfo.TargetLanguage));

        if (targetGroup is null)
            // Create a new group for this language
            GlossaryGroups.Add(new GlossaryGroup(glossaryInfo.TargetLanguage, [glossaryInfo]));
        else
            // Add to existing group
            targetGroup.Glossaries.Add(glossaryInfo);
    }

    /// <summary>
    ///     Determines whether the RemoveGlossary command can be executed
    /// </summary>
    /// <returns>True when a glossary is selected, otherwise false</returns>
    private bool CanRemoveGlossary()
    {
        // Removing is only possible when a glossary is selected
        return SelectedGlossary is not null;
    }

    /// <summary>
    ///     Removes the specified glossary.
    /// </summary>
    /// <param name="glossary">The glossary to remove.</param>
    [RelayCommand(CanExecute = nameof(CanRemoveGlossary))]
    private async Task RemoveGlossary(GlossaryInfo? glossary)
    {
        if (glossary is null) return; // If no glossary is selected, do nothing
        if (!await dialogService.MessageBoxConfirmAsync(this, Strings.RemoveDictionaryConfirmMessage,
                Strings.RemoveDictionaryConfirmCaption)) // Ask for confirmation before removing the glossary
            return;

        if (!glossaryManager.Remove(glossary)) // Remove the glossary
            return; // The file is still there, so the list keeps showing it

        SelectedGlossary = null;
        var found = GlossaryGroups
            .FirstOrDefault(x => Equals(x.TargetLanguage, glossary.TargetLanguage));
        found?.Glossaries.Remove(glossary);
        if (found?.Glossaries.Count == 0)
            GlossaryGroups.Remove(found);
    }
}