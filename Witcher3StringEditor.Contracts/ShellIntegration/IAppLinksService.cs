namespace Witcher3StringEditor.Contracts.ShellIntegration;

/// <summary>
///     Defines a contract for opening the application's external web pages
/// </summary>
public interface IAppLinksService
{
    /// <summary>
    ///     Opens the application's home page
    /// </summary>
    void OpenHomePage();

    /// <summary>
    ///     Opens the page where issues can be reported
    /// </summary>
    void OpenBugsPage();
}
