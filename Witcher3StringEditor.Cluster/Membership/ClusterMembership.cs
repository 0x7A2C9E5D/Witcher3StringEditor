using System.Collections.Concurrent;
using System.Net;
using DotNext.Net.Cluster;
using DotNext.Net.Cluster.Consensus.Raft;
using Serilog;
using Witcher3StringEditor.Cluster.Discovery;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Cluster.Membership;

/// <summary>
///     Keeps the Raft membership in sync with the live instance registry and self-heals a node
///     left without a leader.
/// </summary>
/// <param name="registry">The registry of live application instances</param>
/// <param name="getNode">Returns the local Raft node, or null before it has started</param>
/// <param name="getInstanceId">Returns the identifier of the current instance</param>
/// <param name="isLeader">Reports whether the current instance is the Raft leader</param>
/// <param name="restartAsStandalone">Restarts the node as a standalone cluster</param>
internal sealed class ClusterMembership(
    IInstanceRegistry registry,
    Func<RaftCluster?> getNode,
    Func<Guid> getInstanceId,
    Func<bool> isLeader,
    Func<Task> restartAsStandalone)
{
    private static readonly TimeSpan MaintenanceInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan LeaderlessRestartDelay = TimeSpan.FromSeconds(12);
    private readonly ConcurrentDictionary<string, Guid> endpointOwners = new(StringComparer.OrdinalIgnoreCase);
    private DateTime lastLeaderSeenUtc = DateTime.UtcNow;
    private int restarting;

    /// <summary>
    ///     Records the initial peers and prunes their stale state directories.
    /// </summary>
    /// <param name="peers">The instance registrations known at startup</param>
    public void Initialize(IReadOnlyList<InstanceRegistration> peers)
    {
        // Learn which instance owns each endpoint before the node starts talking to peers
        UpdateEndpointOwners(peers);
        CleanupStateDirectories(peers);
    }

    /// <summary>
    ///     Refreshes the endpoint-to-instance map and returns the live peers.
    /// </summary>
    /// <returns>The live instance registrations</returns>
    public IReadOnlyList<InstanceRegistration> GetLivePeers()
    {
        // Refresh the endpoint owner map from the registry before returning the live peers
        var live = registry.GetLiveInstances();
        UpdateEndpointOwners(live);
        return live;
    }

    /// <summary>
    ///     Gets the instance identifier that owns a Raft endpoint, if known.
    /// </summary>
    /// <param name="endpoint">The Raft endpoint to resolve</param>
    /// <returns>The owning instance identifier, or null when the owner is unknown</returns>
    public Guid? ResolveOwner(string endpoint)
    {
        // Look up the recorded owner, returning null for an unknown endpoint
        return endpointOwners.TryGetValue(endpoint, out var owner) ? owner : null;
    }

    /// <summary>
    ///     Marks leader activity, or logs that consensus is unavailable.
    /// </summary>
    /// <param name="leader">The current leader, or null when consensus is unavailable</param>
    public void RecordLeaderSeen(IClusterMember? leader)
    {
        // Remember when a leader was last observed, even if the current check returned null
        lastLeaderSeenUtc = DateTime.UtcNow;
        if (leader is null)
            Log.Warning("Raft cluster cannot reach consensus; a new leader is required");
    }

    /// <summary>
    ///     Periodically synchronizes membership and attempts self-heal when leaderless.
    /// </summary>
    /// <param name="token">Token that signals the maintenance loop should stop</param>
    /// <returns>A task that represents the asynchronous maintenance loop</returns>
    public async Task RunMaintenanceLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(MaintenanceInterval, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                var livePeers = GetLivePeers();
                var node = getNode();
                if (node is null) continue;

                if (node.Leader is not null) lastLeaderSeenUtc = DateTime.UtcNow;

                if (isLeader())
                    await SynchronizeMembershipAsync(node, livePeers, token).ConfigureAwait(false);
                else
                    await TryRestartAsStandaloneIfIsolatedAsync(livePeers, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // The application is shutting down.
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to maintain the Raft cluster membership");
            }
        }
    }

    /// <summary>
    ///     Refreshes the map from Raft endpoint to owning instance identifier.
    /// </summary>
    /// <param name="registrations">The live instance registrations</param>
    private void UpdateEndpointOwners(IReadOnlyList<InstanceRegistration> registrations)
    {
        var ownId = getInstanceId();
        foreach (var registration in registrations)
            // Record the owner of each remote endpoint; the own entry is skipped
            if (registration.InstanceId != ownId)
                endpointOwners[registration.Address] = registration.InstanceId;
    }

    /// <summary>
    ///     Reconciles the Raft membership with the live peers: adds the missing ones, removes the stale ones.
    /// </summary>
    /// <param name="node">The local Raft cluster node</param>
    /// <param name="livePeers">The live instance registrations</param>
    /// <param name="token">Token that signals the operation should be canceled</param>
    /// <returns>A task that represents the asynchronous reconciliation</returns>
    private async Task SynchronizeMembershipAsync(
        RaftCluster node, IReadOnlyList<InstanceRegistration> livePeers, CancellationToken token)
    {
        var liveAddresses = GetLiveAddresses(livePeers);
        var remoteMembers = GetRemoteMembers(node);

        try
        {
            await AddMissingMembersAsync(node, liveAddresses, remoteMembers, token).ConfigureAwait(false);
            await RemoveStaleMembersAsync(node, liveAddresses, remoteMembers, token).ConfigureAwait(false);
        }
        catch (NotLeaderException)
        {
            // Leadership changed while the membership was being modified; the next tick retries.
        }
        catch (OperationCanceledException)
        {
            // The application is shutting down.
        }
    }

    /// <summary>
    ///     Gets the addresses of the live peers, excluding the current instance.
    /// </summary>
    /// <param name="livePeers">The live instance registrations</param>
    /// <returns>The addresses of the other live instances</returns>
    private HashSet<string> GetLiveAddresses(IReadOnlyList<InstanceRegistration> livePeers)
    {
        var ownId = getInstanceId();
        // Project the other live instances to a case-insensitive set of addresses
        return livePeers
            .Where(x => x.InstanceId != ownId)
            .Select(x => x.Address)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Gets the cluster members hosted by other instances.
    /// </summary>
    /// <param name="node">The local Raft cluster node</param>
    /// <returns>The remote cluster members</returns>
    private static IReadOnlyList<IClusterMember> GetRemoteMembers(RaftCluster node)
    {
        // Exclude the local member and keep only the remote ones
        return [.. node.Members.Where(x => x.IsRemote)];
    }

    /// <summary>
    ///     Adds every live peer that is not a cluster member yet.
    /// </summary>
    /// <param name="node">The local Raft cluster node</param>
    /// <param name="liveAddresses">The addresses of the live peers</param>
    /// <param name="remoteMembers">The current remote cluster members</param>
    /// <param name="token">Token that signals the operation should be canceled</param>
    /// <returns>A task that represents the asynchronous membership update</returns>
    private static async Task AddMissingMembersAsync(RaftCluster node, HashSet<string> liveAddresses,
        IReadOnlyList<IClusterMember> remoteMembers, CancellationToken token)
    {
        // Collect the endpoints of the current remote members for a quick lookup
        var memberAddresses = remoteMembers
            .Select(x => x.EndPoint.ToString() ?? string.Empty)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var address in liveAddresses.Where(x => !memberAddresses.Contains(x)))
        {
            // Skip addresses that are not valid IP endpoints
            if (!IPEndPoint.TryParse(address, out var endpoint)) continue;
            Log.Information("Adding Raft member {Address}", address);
            await node.AddMemberAsync(endpoint, token).ConfigureAwait(false);
        }
    }

    /// <summary>
    ///     Removes the cluster members whose instance is no longer live.
    /// </summary>
    /// <param name="node">The local Raft cluster node</param>
    /// <param name="liveAddresses">The addresses of the live peers</param>
    /// <param name="remoteMembers">The current remote cluster members</param>
    /// <param name="token">Token that signals the operation should be canceled</param>
    /// <returns>A task that represents the asynchronous membership update</returns>
    private static async Task RemoveStaleMembersAsync(RaftCluster node, HashSet<string> liveAddresses,
        IReadOnlyList<IClusterMember> remoteMembers, CancellationToken token)
    {
        // Remove every remote member whose endpoint no longer belongs to a live instance
        foreach (var endpoint in remoteMembers
                     .Where(x => !liveAddresses.Contains(x.EndPoint.ToString() ?? string.Empty))
                     .Select(x => x.EndPoint))
        {
            Log.Information("Removing stale Raft member {@Address}", endpoint);
            await node.RemoveMemberAsync(endpoint, token).ConfigureAwait(false);
        }
    }

    /// <summary>
    ///     A follower cannot remove a dead leader from the membership, so a node left alone in a
    ///     two-node cluster restarts as a standalone cluster instead of blocking all writes.
    /// </summary>
    /// <param name="livePeers">The live instance registrations</param>
    /// <param name="token">Token that signals the restart should be canceled</param>
    /// <returns>A task that represents the asynchronous self-heal attempt</returns>
    private async Task TryRestartAsStandaloneIfIsolatedAsync(IReadOnlyList<InstanceRegistration> livePeers,
        CancellationToken token)
    {
        var ownId = getInstanceId();
        if (livePeers.Any(x => x.InstanceId != ownId)) return;
        if (DateTime.UtcNow - lastLeaderSeenUtc < LeaderlessRestartDelay) return;
        if (Interlocked.Exchange(ref restarting, 1) == 1) return;

        try
        {
            Log.Warning("No Raft leader and no live peers remain; restarting as a standalone node");
            await restartAsStandalone().WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The application is shutting down.
        }
        finally
        {
            Interlocked.Exchange(ref restarting, 0);
        }
    }

    /// <summary>
    ///     Deletes Raft state directories that no longer belong to a live or current instance.
    /// </summary>
    /// <param name="peers">The instance registrations known at startup</param>
    private void CleanupStateDirectories(IReadOnlyList<InstanceRegistration> peers)
    {
        // State directories live under the cluster registry directory
        var root = Path.Combine(AppPaths.ClusterRegistryDirectory, "State");
        if (!Directory.Exists(root)) return;

        // Collect the directory names (instance ids without dashes) that are still in use
        var live = peers.Select(x => x.InstanceId.ToString("N")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        live.Add(getInstanceId().ToString("N"));
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            var name = Path.GetFileName(directory);
            // Keep the state directory of every live or current instance
            if (live.Contains(name)) continue;
            try
            {
                Directory.Delete(directory, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A directory still locked by another process is retried on a later launch
                Log.Debug(ex, "Failed to remove the stale Raft state directory {Directory}", directory);
            }
        }
    }
}