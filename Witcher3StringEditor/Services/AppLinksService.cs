using Witcher3StringEditor.Contracts.ShellIntegration;

namespace Witcher3StringEditor.Services;

/// <summary>
///     Opens the application's external web pages
/// </summary>
internal sealed class AppLinksService(IShellLaunchService shellLaunchService) : IAppLinksService
{
    private static readonly Uri HomePage = new("https://www.nexusmods.com/witcher3/mods/10032");
    private static readonly Uri BugsPage = new(HomePage, "?tab=bugs");

    /// <summary>
    ///     Opens the application's home page
    /// </summary>
    public void OpenHomePage()
    {
        shellLaunchService.Launch(HomePage.AbsoluteUri);
    }

    /// <summary>
    ///     Opens the page where issues can be reported
    /// </summary>
    public void OpenBugsPage()
    {
        shellLaunchService.Launch(BugsPage.AbsoluteUri);
    }
}
