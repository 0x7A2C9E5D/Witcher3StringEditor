using System.ComponentModel;
using System.Windows;
using HanumanInstitute.MvvmDialogs;
using MessageBox = iNKORE.UI.WPF.Modern.Controls.MessageBox;

namespace Witcher3StringEditor.Shared.Extensions;

/// <summary>
///     How important a notification is. View models use this instead of a platform icon enum;
///     the dialog layer maps it to the icon rendered by the current theme.
/// </summary>
public enum MessageBoxIcon
{
    /// <summary>Neutral information.</summary>
    Information,

    /// <summary>Something is off, but the flow can continue.</summary>
    Warning,

    /// <summary>An operation failed.</summary>
    Error
}

/// <summary>
///     Adds themed message boxes to <see cref="IDialogService" />, so that view models can inform or
///     question the user themselves instead of asking the view to do it.
/// </summary>
/// <remarks>
///     The API deliberately avoids platform enumeration types such as
///     <c>System.Windows.MessageBoxImage</c>: those are mapped here, in the dialog layer, which is
///     the only place that is allowed to know about them.
/// </remarks>
public static class DialogServiceExtensions
{
    /// <param name="service">The dialog service that the message box helpers are added to.</param>
    extension(IDialogService service)
    {
        /// <summary>
        ///     Shows a notification dialog that the user can choose to dismiss.
        /// </summary>
        /// <param name="owner">The view model that owns the calling view, used to parent the dialog.</param>
        /// <param name="content">The message text displayed in the dialog.</param>
        /// <param name="title">The caption shown in the dialog title bar.</param>
        /// <param name="severity">The icon severity used to render the dialog.</param>
        /// <returns>A task that completes once the dialog has been shown.</returns>
        public Task MessageBoxNotifyAsync(INotifyPropertyChanged owner,
            string content,
            string title,
            MessageBoxIcon severity = MessageBoxIcon.Information)
        {
            // Show an informational box with a single OK button; the result is ignored on purpose.
            return Task.FromResult(ShowMessageBox(service, owner, content, title, MessageBoxButton.OK, severity));
        }

        /// <summary>
        ///     Shows a confirmation dialog that the user can choose to confirm or cancel.
        /// </summary>
        /// <param name="owner">The view model that owns the calling view, used to parent the dialog.</param>
        /// <param name="content">The question text displayed in the dialog.</param>
        /// <param name="title">The caption shown in the dialog title bar.</param>
        /// <param name="severity">The icon severity used to render the dialog.</param>
        /// <returns>A task that completes with true if the user confirmed; otherwise false.</returns>
        public Task<bool> MessageBoxConfirmAsync(INotifyPropertyChanged owner,
            string content,
            string title,
            MessageBoxIcon severity = MessageBoxIcon.Information)
        {
            // Show a Yes/No box and convert the result into a boolean answer.
            return Task.FromResult(ShowMessageBox(service, owner, content, title, MessageBoxButton.YesNo, severity) ==
                                   MessageBoxResult.Yes);
        }
    }

    /// <summary>
    ///     Shows a message box with the specified content, caption, button, and icon.
    /// </summary>
    /// <param name="service">The dialog service used to resolve the window that owns the view model.</param>
    /// <param name="owner">The view model that owns the calling view; must not be null.</param>
    /// <param name="content">The message text displayed in the dialog.</param>
    /// <param name="caption">The caption shown in the dialog title bar.</param>
    /// <param name="button">The button set displayed in the dialog.</param>
    /// <param name="severity">The icon severity used to render the dialog.</param>
    /// <returns>The result of the message box indicating which button the user pressed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="owner" /> is null.</exception>
    private static MessageBoxResult ShowMessageBox(
        IDialogService service,
        INotifyPropertyChanged owner,
        string content,
        string caption,
        MessageBoxButton button,
        MessageBoxIcon severity)
    {
        ArgumentNullException.ThrowIfNull(owner);

        // The owner is resolved through the dialog manager to keep the box on top of the window
        // that owns the calling view model, matching how the other framework dialogs behave.
        return service.DialogManager.FindViewByViewModel(owner)?.RefObj is not Window ownerWindow
            ? MessageBox.Show(content, caption, button, ToMessageBoxImage(severity))
            : MessageBox.Show(ownerWindow, content, caption, button, ToMessageBoxImage(severity));
    }

    /// <summary>
    ///     Maps the <see cref="MessageBoxIcon" /> to the <see cref="MessageBoxImage" />
    /// </summary>
    /// <param name="icon">The severity icon requested by the caller.</param>
    /// <returns>The matching platform message box image.</returns>
    private static MessageBoxImage ToMessageBoxImage(MessageBoxIcon icon)
    {
        // Map known severities explicitly and fall back to the informational icon.
        return icon switch
        {
            MessageBoxIcon.Error => MessageBoxImage.Error,
            MessageBoxIcon.Warning => MessageBoxImage.Warning,
            _ => MessageBoxImage.Information
        };
    }
}