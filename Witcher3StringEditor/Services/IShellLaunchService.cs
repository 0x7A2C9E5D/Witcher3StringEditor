namespace Witcher3StringEditor.Services;

/// <summary>
///     Defines a contract for handing a target to the operating system shell
/// </summary>
internal interface IShellLaunchService
{
    /// <summary>
    ///     Launches the target with its registered application; failures are logged only
    /// </summary>
    /// <param name="target">The full path or URL to hand to the shell</param>
    void Launch(string target);
}
