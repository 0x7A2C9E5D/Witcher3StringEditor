namespace Witcher3StringEditor.Cluster.Runtime;

/// <summary>
///     Process-wide leadership state of the local Raft node. Services that own resources shared
///     by all instances, such as the settings file, ask this contract before writing.
/// </summary>
public interface IClusterLeadership
{
    /// <summary>
    ///     Gets a value indicating whether this instance currently owns the shared resources.
    ///     Without a running cluster the instance is on its own and remains the owner.
    /// </summary>
    bool IsLeader { get; }

    /// <summary>
    ///     Registers the resolver that reports the role of the cluster runtime on demand.
    /// </summary>
    /// <param name="isLeader">Returns true when this instance is the Raft leader</param>
    void Attach(Func<bool> isLeader);
}

/// <summary>
///     Process-wide leadership state of the local Raft node.
/// </summary>
public sealed class ClusterLeadership : IClusterLeadership
{
    /// <summary>
    ///     Resolves the current leadership from the attached cluster runtime
    /// </summary>
    private volatile Func<bool>? leaderResolver;

    /// <summary>
    ///     Gets a value indicating whether this instance currently owns the shared resources.
    ///     Without a running cluster the instance is on its own and remains the owner.
    /// </summary>
    public bool IsLeader =>
        leaderResolver?.Invoke() ?? true; // No attached runtime means this instance owns its resources

    /// <summary>
    ///     Registers the resolver that reports the role of the cluster runtime on demand.
    /// </summary>
    /// <param name="isLeader">Returns true when this instance is the Raft leader</param>
    public void Attach(Func<bool> isLeader)
    {
        // The resolver is queried on every read, so leadership changes need no further notification
        leaderResolver = isLeader;
    }
}