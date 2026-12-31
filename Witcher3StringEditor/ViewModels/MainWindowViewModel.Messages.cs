using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using Witcher3StringEditor.Models;
using Witcher3StringEditor.Shared.Messaging;

namespace Witcher3StringEditor.ViewModels;

/// <summary>
///     Messenger wiring: every message this view model subscribes to, and what each one updates.
/// </summary>
internal partial class MainWindowViewModel
{
    /// <summary>
    ///     Registers all message handlers for the view model
    /// </summary>
    private void RegisterMessengerHandlers()
    {
        RegisterFileMessageHandlers(); // Register file message handlers
        RegisterDocumentMessageHandlers(); // Register document message handlers
        RegisterSettingsMessageHandlers(); // Register settings message handlers
        RegisterSearchMessageHandlers(); // Register search message handlers
        RegisterGlossarySupportMessageHandler(); // Register glossary support message handler
    }

    /// <summary>
    ///     Registers message handlers for file-related messages
    /// </summary>
    private void RegisterFileMessageHandlers()
    {
        WeakReferenceMessenger.Default.Register<MainWindowViewModel, ValueChangedMessage<string>, string>(
            // ReSharper disable once AsyncVoidMethod
            this,
            MessageTokens.RecentFileOpened,
            async void (_, m) => { await LoadFileAsync(m.Value); }); // Open the requested file
    }

    /// <summary>
    ///     Registers message handlers for document-related messages
    /// </summary>
    private void RegisterDocumentMessageHandlers()
    {
        WeakReferenceMessenger.Default.Register<MainWindowViewModel, ValueChangedMessage<bool>, string>(
            this,
            MessageTokens.DocumentSaved,
            (_, _) => MarkDocumentSaved()); // Clear the unsaved state after a successful save
    }

    /// <summary>
    ///     Registers message handlers for settings-related messages
    /// </summary>
    private void RegisterSettingsMessageHandlers()
    {
        // Register handler for GameExe path change notifications
        WeakReferenceMessenger.Default
            .Register<MainWindowViewModel, ValueChangedMessage<bool>, string>(this, MessageTokens.GameExePathChanged,
                (_, _) => PlayGameCommand
                    .NotifyCanExecuteChanged()); // Update PlayGame command state when GameExe path changes
    }

    /// <summary>
    ///     Registers message handlers for search-related messages
    /// </summary>
    private void RegisterSearchMessageHandlers()
    {
        // Take over the paged source recomputed by the search and paging logic
        WeakReferenceMessenger.Default.Register<MainWindowViewModel, List<W3StringItem>, string>(
            this,
            MessageTokens.DataGridPagedSourceChanged,
            (_, m) => { PagedSource = m; });
    }

    /// <summary>
    ///     Registers a handler to monitor changes to the translator setting and updates glossary support accordingly.
    /// </summary>
    private void RegisterGlossarySupportMessageHandler()
    {
        // Only the Microsoft translator provides glossary support
        WeakReferenceMessenger.Default.Register<MainWindowViewModel, ValueChangedMessage<string>, string>(
            this,
            MessageTokens.TranslatorChanged,
            (_, m) => { IsSupportGlossary = m.Value == "MicrosoftTranslator"; });
    }
}