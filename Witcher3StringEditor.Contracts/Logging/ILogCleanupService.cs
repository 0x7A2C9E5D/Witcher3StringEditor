namespace Witcher3StringEditor.Contracts.Logging;

/// <summary>
///     Defines a contract for removing old log files from the log directory
/// </summary>
public interface ILogCleanupService
{
    /// <summary>
    ///     Deletes all log files except the most recently written one
    /// </summary>
    void Cleanup();
}
