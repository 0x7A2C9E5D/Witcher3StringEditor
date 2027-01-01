using System.Net;
using DotNext.Net.Cluster;
using DotNext.Net.Cluster.Consensus.Raft;
using DotNext.Net.Cluster.Consensus.Raft.StateMachine;
using Serilog;
using Witcher3StringEditor.Cluster.Records;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Cluster.Raft;

/// <summary>
///     Creates and owns the Raft node and its write-ahead log for one application instance.
/// </summary>
internal sealed class RaftNodeHost
{
    /// <summary>
    ///     The write-ahead log backing the local Raft node
    /// </summary>
    private WriteAheadLog? auditTrail;

    /// <summary>
    ///     The local Raft cluster node
    /// </summary>
    private RaftCluster? node;

    /// <summary>
    ///     The state machine that materializes replicated records
    /// </summary>
    private SharedRecordsStateMachine? stateMachine;

    /// <summary>
    ///     Gets the current Raft node, if it has been started.
    /// </summary>
    public RaftCluster? Node => Volatile.Read(ref node); // Volatile read: the field is swapped from other threads

    /// <summary>
    ///     Gets a value indicating whether this node currently owns leadership.
    /// </summary>
    public bool IsLeader =>
        Node is
        {
            LeadershipToken.IsCancellationRequested: false
        }; // Node exists and its leadership token is still live

    /// <summary>
    ///     Occurs when the Raft leader changes.
    /// </summary>
    public event Action<ICluster, IClusterMember?>? LeaderChanged;

    /// <summary>
    ///     Occurs when the state machine produces a replicated snapshot.
    /// </summary>
    public event Action<SharedRecordsSnapshot>? SnapshotProduced;

    /// <summary>
    ///     Creates and starts a node using state persisted under the instance directory.
    /// </summary>
    /// <param name="instanceId">The unique identifier of the application instance</param>
    /// <param name="localEndpoint">The endpoint other instances use to reach this node</param>
    /// <param name="coldStart">True when this instance bootstraps a new cluster</param>
    /// <param name="token">Token that signals startup should be canceled</param>
    /// <returns>A task that represents the asynchronous start operation</returns>
    public async Task StartAsync(
        Guid instanceId,
        IPEndPoint localEndpoint,
        bool coldStart,
        CancellationToken token)
    {
        var stateDirectory = new DirectoryInfo(Path.Combine(
            AppPaths.ClusterRegistryDirectory, "State", instanceId.ToString("N")));
        Directory.CreateDirectory(stateDirectory.FullName);

        // Snapshots live in their own folder so they never collide with the log segments.
        var machine = new SharedRecordsStateMachine(stateDirectory.CreateSubdirectory("Snapshots"));
        await machine.RestoreAsync(token).ConfigureAwait(false);
        machine.SnapshotProduced += OnSnapshotProduced;
        stateMachine = machine;

        var wal = new WriteAheadLog(
            new WriteAheadLog.Options { Location = stateDirectory.FullName }, machine);

        RaftCluster? raftNode = null;
        try
        {
            raftNode = new RaftCluster(new RaftCluster.TcpConfiguration(localEndpoint)
            {
                GracefulShutdownTimeout = TimeSpan.FromSeconds(2)
            })
            {
                ColdStart = coldStart,
                ConfigurationStorage = null, // in-memory membership, rebuilt from the instance registry
                ElectionTimeoutBoundaries = new ElectionTimeout
                {
                    LowerValue = 500,
                    UpperValue = 1200
                },
                RequestTimeout = TimeSpan.FromSeconds(5),
                AuditTrail = wal
            };
            raftNode.LeaderChanged += OnLeaderChanged;

            await raftNode.StartAsync(token).ConfigureAwait(false);
        }
        catch
        {
            // A failed start leaves the log handles and the snapshot subscription behind;
            // releasing them keeps a later start from hitting a file this process still holds.
            raftNode?.LeaderChanged -= OnLeaderChanged;
            machine.SnapshotProduced -= OnSnapshotProduced;
            stateMachine = null;
            await wal.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        auditTrail = wal;
        Volatile.Write(ref node, raftNode);
        machine.PublishCurrentState();
    }

    /// <summary>
    ///     Stops the node and disposes its write-ahead log.
    /// </summary>
    /// <returns>A task that represents the asynchronous stop operation</returns>
    public async Task StopAsync()
    {
        // Detach the node first so readers never observe a node that is being stopped
        var raftNode = Interlocked.Exchange(ref node, null);
        if (raftNode is not null)
        {
            raftNode.LeaderChanged -= OnLeaderChanged;
            try
            {
                // Bound the graceful stop so a stuck node cannot hold up application exit
                await raftNode.StopAsync(CancellationToken.None)
                    .WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to stop the Raft node gracefully");
            }
        }

        // Stop listening for snapshots before the state machine and its log are released
        stateMachine?.SnapshotProduced -= OnSnapshotProduced;

        var wal = Interlocked.Exchange(ref auditTrail, null);
        if (wal is not null)
            try
            {
                // Closing the log releases the file handles held under the instance state directory
                await wal.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to dispose the Raft write-ahead log");
            }

        stateMachine = null;
    }

    /// <summary>
    ///     Gets the endpoint other instances use to reach this node.
    /// </summary>
    /// <returns>The local member address, or an empty string when the node is not running</returns>
    public string GetLocalAddress()
    {
        // The address is only known while a node exists; otherwise report an empty address
        return Node?.LocalMemberAddress.ToString() ?? string.Empty;
    }

    /// <summary>
    ///     Forwards the Raft leadership change to subscribers.
    /// </summary>
    /// <param name="sender">The cluster whose leadership changed</param>
    /// <param name="leader">The new leader, or null when no leader is available</param>
    private void OnLeaderChanged(ICluster sender, IClusterMember? leader)
    {
        // Relay the event unchanged; the runtime that subscribes decides what a new leader means
        LeaderChanged?.Invoke(sender, leader);
    }

    /// <summary>
    ///     Forwards a replicated snapshot to subscribers.
    /// </summary>
    /// <param name="snapshot">The replicated shared records snapshot</param>
    private void OnSnapshotProduced(SharedRecordsSnapshot snapshot)
    {
        // Relay the snapshot unchanged to the runtime that applies it
        SnapshotProduced?.Invoke(snapshot);
    }
}