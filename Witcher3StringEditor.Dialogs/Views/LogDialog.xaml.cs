namespace Witcher3StringEditor.Dialogs.Views;

/// <summary>
///     Interaction logic for LogDialog.xaml
///     This dialog displays application logs in a data grid with search and pagination capabilities
/// </summary>
public partial class LogDialog
{
    /// <summary>
    ///     Initializes a new instance of the LogDialog class.
    ///     Grid search and disposal are handled through attached behaviors.
    /// </summary>
    public LogDialog()
    {
        InitializeComponent(); // Initialize the UI components defined in the XAML file
    }
}