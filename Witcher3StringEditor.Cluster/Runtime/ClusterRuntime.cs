using System.Net;
using System.Net.Sockets;
using DotNext.Net.Cluster;
using Serilog;
using Witcher3StringEditor.Cluster.Discovery;
using Witcher3StringEditor.Cluster.Membership;
using Witcher3StringEditor.Cluster.Raft;
using Witcher3StringEditor.Cluster.Records;
using Witcher3StringEditor.Cluster.Replication;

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

/// <summary>
///     Receiver of the local record mutations that must be replicated.
/// </summary>
public interface ISharedRecordPublisher
{
    /// <summary>
    ///     Queues a local record mutation for replication.
    /// </summary>
    /// <param name="command">The record mutation to replicate</param>
    void Publish(SharedRecordCommand command);
}

/// <summary>
///     Composes the Raft node host, record replicator and membership manager into one runtime.
///     Orchestration only: each concern lives in its own component.
/// </summary>
/// <param name="state">The coordinator that owns the replicated shared records</param>
/// <param name="registry">The registry of live application instances</param>
/// <param name="leadership">The process-wide leadership state</param>
public sealed class ClusterRuntime(
    ISharedRecordsCoordinator state,
    IInstanceRegistry registry,
    IClusterLeadership leadership) : IClusterRuntime, ISharedRecordPublisher, IDisposable
{
    private readonly RaftNodeHost host = new();
    private Guid instanceId;
    private CancellationTokenSource? lifetime;
    private IPEndPoint? localEndpoint;
    private ClusterMembership? membership;
    private RecordReplicator? replicator;

    /// <summary>
    ///     Starts the local cluster and begins replicating shared records.
    /// </summary>
    public void Start()
    {
        instanceId = Guid.NewGuid();
        localEndpoint = ReserveLoopbackEndpoint();
        lifetime = new CancellationTokenSource();

        replicator = new RecordReplicator(
            () => host.Node,
            address => membership?.ResolveOwner(address),
            () => { membership?.GetLivePeers(); });
        replicator.Attach(instanceId);

        membership = new ClusterMembership(
            registry,
            () => host.Node,
            () => instanceId,
            () => host.IsLeader,
            RestartAsStandaloneAsync);

        state.AttachPublisher(this);
        leadership.Attach(() => host.IsLeader);
        host.LeaderChanged += OnLeaderChanged;
        host.SnapshotProduced += OnSnapshotProduced;

        registry.Register(instanceId, localEndpoint.ToString());
        var peers = registry.GetLiveInstances();
        membership.Initialize(peers);

        // The first live instance bootstraps the cluster; later ones stay frozen until the
        // leader adds them, which prevents two independent single-node clusters from electing.
        var coldStart = peers.All(x => x.InstanceId == instanceId);
        var token = lifetime.Token;
        _ = Task.Run(() => RunAsync(coldStart, token), token);
    }

    /// <summary>
    ///     Flushes pending records and stops the local cluster.
    /// </summary>
    /// <returns>A task that represents the asynchronous stop operation</returns>
    public async Task StopAsync()
    {
        try
        {
            // Give pending mutations a bounded amount of time to reach the replicated state
            await state.FlushAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            Log.Warning(ex, "Shared records were not fully replicated before shutdown");
        }

        // Cancel the background loops before stopping the node they depend on
        if (lifetime is { } cancellation) await cancellation.CancelAsync().ConfigureAwait(false);

        host.LeaderChanged -= OnLeaderChanged;
        host.SnapshotProduced -= OnSnapshotProduced;
        await host.StopAsync().ConfigureAwait(false);

        // Leave the registry so other instances stop treating this one as live
        registry.Unregister(instanceId);
        lifetime?.Dispose();
        lifetime = null;
    }

    /// <summary>
    ///     Releases the lifetime and replication resources owned by the runtime.
    /// </summary>
    public void Dispose()
    {
        // Release the shutdown token source and the replication resources; both fields are cleared afterwards
        lifetime?.Dispose();
        lifetime = null;
        replicator?.Dispose();
        replicator = null;
    }

    /// <summary>
    ///     Queues a local record mutation for replication.
    /// </summary>
    /// <param name="command">The record mutation to replicate</param>
    public void Publish(SharedRecordCommand command)
    {
        // The replicator only exists once Start has run; mutations published before that are dropped
        replicator?.Publish(command);
    }

    /// <summary>
    ///     Starts the Raft node and runs the replication and membership loops until canceled.
    /// </summary>
    /// <param name="coldStart">True when this instance bootstraps a new cluster</param>
    /// <param name="token">Token that signals runtime shutdown</param>
    private async Task RunAsync(bool coldStart, CancellationToken token)
    {
        try
        {
            // Start the node first; the replication and membership loops require a running node
            await StartCoreAsync(coldStart, token).ConfigureAwait(false);
            await Task.WhenAll(
                replicator!.RunPublishLoopAsync(state.NotifyUpdateCompleted, token),
                replicator.RunPipeServerAsync(token),
                membership!.RunMaintenanceLoopAsync(token)).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The runtime is shutting down.
        }
        catch (ObjectDisposedException)
        {
            // The runtime has already been disposed.
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Raft cluster pipeline stopped unexpectedly");
        }
    }

    /// <summary>
    ///     Starts the Raft node, publishes the current records and registers the reachable address.
    /// </summary>
    /// <param name="coldStart">True when this instance bootstraps a new cluster</param>
    /// <param name="token">Token that signals runtime shutdown</param>
    private async Task StartCoreAsync(bool coldStart, CancellationToken token)
    {
        // Start the node on the reserved endpoint, then hand it every record this instance knows
        await host.StartAsync(instanceId, localEndpoint!, coldStart, token).ConfigureAwait(false);
        replicator!.PublishAll(state.CreateCurrentSnapshot());
        // The started node reports its real listening address, which replaces the reserved one
        registry.Register(instanceId, host.GetLocalAddress());

        Log.Information(
            "Raft node {InstanceId} started at {Address} (cold start: {ColdStart})",
            instanceId, host.GetLocalAddress(), coldStart);
    }

    /// <summary>
    ///     Tracks leadership changes and re-publishes local records after joining a remote leader.
    /// </summary>
    /// <param name="sender">The cluster whose leadership changed</param>
    /// <param name="leader">The new leader, or null when no leader is available</param>
    private void OnLeaderChanged(ICluster sender, IClusterMember? leader)
    {
        membership?.RecordLeaderSeen(leader);
        if (leader is null || !leader.IsRemote || lifetime is not { IsCancellationRequested: false } cancellation)
            return;

        // Re-publish local records after joining a leader: anything written while this node
        // was still standalone must reach the replicated state. Last-writer-wins rejects stale values.
        var token = cancellation.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), token).ConfigureAwait(false);
                if (!token.IsCancellationRequested)
                    replicator?.PublishAll(state.CreateCurrentSnapshot());
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                // The application is shutting down.
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Failed to re-publish local records after the leader changed");
            }
        }, token);
    }

    /// <summary>
    ///     Applies a replicated snapshot to the shared record coordinator on the UI thread.
    /// </summary>
    /// <param name="snapshot">The replicated snapshot to apply</param>
    private void OnSnapshotProduced(SharedRecordsSnapshot snapshot)
    {
        try
        {
            // The coordinator applies the snapshot to its bindable collections on the UI thread
            state.ApplySnapshot(snapshot);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to apply the replicated shared records to the UI");
        }
    }

    /// <summary>
    ///     Restarts this node as a standalone cluster after it becomes isolated from the leader.
    /// </summary>
    /// <returns>A task that represents the asynchronous restart operation</returns>
    private async Task RestartAsStandaloneAsync()
    {
        // Drop the unreachable cluster and bootstrap a new one on the same endpoint and state directory
        await host.StopAsync().ConfigureAwait(false);
        if (lifetime is not { IsCancellationRequested: false } cancellation) return;

        await host.StartAsync(instanceId, localEndpoint!, true, cancellation.Token).ConfigureAwait(false);
        // Re-publish the local records so the restarted node does not start empty
        replicator?.PublishAll(state.CreateCurrentSnapshot());
        registry.Register(instanceId, host.GetLocalAddress());
    }

    /// <summary>
    ///     Reserves a free loopback endpoint for the local Raft node.
    /// </summary>
    /// <returns>The reserved loopback endpoint</returns>
    private static IPEndPoint ReserveLoopbackEndpoint()
    {
        // Binding port 0 lets the OS pick a free port; the listener is closed again before returning it
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return new IPEndPoint(IPAddress.Loopback, port);
    }
}