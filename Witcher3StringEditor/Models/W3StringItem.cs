using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Witcher3StringEditor.Contracts.W3Strings;

namespace Witcher3StringEditor.Models;

/// <summary>
///     Represents The Witcher 3 string item model
///     Implements the ITrackableW3StringItem interface and provides observable properties for data binding
///     This class extends the basic The Witcher 3 string item with tracking capabilities and cloning functionality
/// </summary>
public partial class W3StringItem : ObservableObject, ITrackableW3StringItem
{
    /// <summary>
    ///     Initializes a new instance of the W3StringItem class by copying values from another IW3StringItem
    /// </summary>
    /// <param name="iw3Iw3StringItem">The source IW3StringItem to copy values from</param>
    public W3StringItem(IW3StringItem iw3Iw3StringItem)
    {
        // Copy every field of the source; TrackingId is not copied, each instance gets its own
        StrId = iw3Iw3StringItem.StrId;
        KeyHex = iw3Iw3StringItem.KeyHex;
        KeyName = iw3Iw3StringItem.KeyName;
        OldText = iw3Iw3StringItem.OldText;
        Text = iw3Iw3StringItem.Text;
    }

    /// <summary>
    ///     Initializes a new instance of the W3StringItem class
    ///     Creates an empty W3StringItem with default values
    /// </summary>
    public W3StringItem()
    {
        // All properties keep the defaults declared with them
    }

    /// <summary>
    ///     Gets a value indicating whether the Text property has been modified from its original value
    /// </summary>
    public bool IsModified => !string.IsNullOrEmpty(OldText); // OldText is filled on the first edit

    /// <summary>
    ///     Gets or sets the hexadecimal key of The Witcher 3 string item
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    public partial string KeyHex { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the key name of The Witcher 3 string item
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    public partial string KeyName { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the original text of The Witcher 3 string item
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModified))]
    [NotifyCanExecuteChangedFor(nameof(ResetTextCommand))]
    public partial string OldText { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the string ID of The Witcher 3 string item
    ///     This property supports data binding through the ObservableObject base class
    /// </summary>
    [ObservableProperty]
    public partial string StrId { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the current text of The Witcher 3 string item
    ///     This property supports data binding through the ObservableObject base class
    ///     When this property changes, if OldText is empty, it will be set to the previous Text value
    /// </summary>
    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>
    ///     Gets the unique tracking identifier for this item
    ///     Used to track and identify specific instances of The Witcher 3 string items throughout the application
    /// </summary>
    public Guid TrackingId { get; } = Guid.NewGuid();

    /// <summary>
    ///     Creates a shallow copy of the current W3StringItem
    /// </summary>
    /// <returns>A shallow copy of the current object</returns>
    public object Clone()
    {
        // Shallow copy is enough: every member is an immutable string, a Guid or a plain value
        return MemberwiseClone();
    }

    /// <summary>
    ///     Called when the Text property is changing
    ///     If OldText is empty, it sets OldText to the current Text value
    /// </summary>
    /// <param name="value">The new value of the Text property</param>
    // ReSharper disable once UnusedParameterInPartialMethod
    partial void OnTextChanging(string value)
    {
        // Remember the pre-edit text once, so later edits keep the original value
        if (string.IsNullOrWhiteSpace(OldText)) OldText = Text;
    }

    /// <summary>
    ///     Determines whether the ResetText command can be executed
    /// </summary>
    /// <returns>True when an original text is remembered and can be restored; otherwise, false</returns>
    private bool CanResetText()
    {
        // Reset is only meaningful while a modification can be reverted
        return IsModified;
    }

    /// <summary>
    ///     Resets the Text property to the value of OldText and clears OldText
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanResetText))]
    private void ResetText()
    {
        // Restore the original text first, then drop it so the item is no longer marked as modified
        Text = OldText;
        OldText = string.Empty;
    }
}