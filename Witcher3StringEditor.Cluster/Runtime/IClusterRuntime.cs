namespace Witcher3StringEditor.Cluster.Runtime;

/// <summary>
///     Owns the lifecycle of the local Raft cluster used for shared record replication.
/// </summary>
public interface IClusterRuntime
{
    /// <summary>
    ///     Starts the local cluster and begins replicating shared records.
    /// </summary>
    void Start();

    /// <summary>
    ///     Flushes pending records and stops the local cluster.
    /// </summary>
    /// <returns>A task that represents the asynchronous stop operation</returns>
    Task StopAsync();
}
