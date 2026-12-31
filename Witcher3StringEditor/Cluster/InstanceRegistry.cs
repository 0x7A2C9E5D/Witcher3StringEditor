using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Serilog;
using Witcher3StringEditor.Shared.Application;

namespace Witcher3StringEditor.Cluster;

/// <summary>
///     Metadata describing one running instance of the application.
/// </summary>
/// <param name="InstanceId">The unique identifier of the instance</param>
/// <param name="Address">The endpoint peers use to reach the instance</param>
/// <param name="ProcessId">The operating-system process identifier</param>
/// <param name="UpdatedAtUtc">The time of the last registration heartbeat</param>
internal sealed record InstanceRegistration(
    Guid InstanceId,
    string Address,
    int ProcessId,
    DateTime UpdatedAtUtc);

/// <summary>
///     Maintains a metadata-only registry of running instances so that new processes can find
///     peers to join. No application records are ever written to this registry.
/// </summary>
internal interface IInstanceRegistry : IDisposable
{
    /// <summary>
    ///     Registers the current instance under the address peers use to reach it.
    /// </summary>
    /// <param name="instanceId">The unique identifier of the instance</param>
    /// <param name="address">The endpoint peers use to reach the instance</param>
    void Register(Guid instanceId, string address);

    /// <summary>
    ///     Returns the live registrations and prunes entries whose process no longer exists.
    /// </summary>
    /// <returns>The live instance registrations</returns>
    IReadOnlyList<InstanceRegistration> GetLiveInstances();

    /// <summary>
    ///     Removes the current instance from the registry.
    /// </summary>
    /// <param name="instanceId">The unique identifier of the instance</param>
    void Unregister(Guid instanceId);
}

/// <summary>
///     Maintains a metadata-only registry of running instances so that new processes can find
///     peers to join. No application records are ever written to this registry.
/// </summary>
internal sealed class InstanceRegistry : IInstanceRegistry
{
    private const string FileName = "instances.json";
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(30);
    private readonly string filePath = Path.Combine(AppPaths.ClusterRegistryDirectory, FileName);

    private readonly string mutexName = DebugHelper.IsDebug
        ? "Witcher3StringEditor_ClusterRegistry_Debug"
        : "Witcher3StringEditor_ClusterRegistry";

    private Timer? heartbeat;

    /// <summary>
    ///     Stops the heartbeat timer.
    /// </summary>
    public void Dispose()
    {
        // Release the background heartbeat timer
        StopHeartbeat();
    }

    /// <summary>
    ///     Registers the current instance. The address is the named pipe through which peers
    ///     exchange shared records.
    /// </summary>
    /// <param name="instanceId">The unique identifier of the instance</param>
    /// <param name="address">The endpoint peers use to reach the instance</param>
    public void Register(Guid instanceId, string address)
    {
        // Make sure the registry directory exists before the file is written
        Directory.CreateDirectory(AppPaths.ClusterRegistryDirectory);
        var registered = WithMutexLock(() =>
        {
            var registrations = Load();
            if (registrations is null) return false;

            // Drop entries whose process has exited or that stopped heartbeating
            registrations.RemoveAll(x => !IsAlive(x));
            // Replace any previous registration of this instance
            registrations.RemoveAll(x => x.InstanceId == instanceId);
            registrations.Add(new InstanceRegistration(instanceId, address,
                Environment.ProcessId, DateTime.UtcNow));
            return Save(registrations);
        });

        // Only keep the registration fresh when it was persisted
        if (registered) StartHeartbeat(instanceId);
    }

    /// <summary>
    ///     Returns the live registrations and prunes entries whose process no longer exists.
    /// </summary>
    /// <returns>The live instance registrations</returns>
    public IReadOnlyList<InstanceRegistration> GetLiveInstances()
    {
        // An absent registry file means no instance has registered yet
        if (!File.Exists(filePath)) return [];
        IReadOnlyList<InstanceRegistration> live = [];
        WithMutexLock(() =>
        {
            var registrations = Load();
            if (registrations is null) return false;

            // Keep only the registrations whose instance is still alive
            live = [.. registrations.Where(IsAlive)];
            // Persist the pruned list when stale entries were dropped
            return live.Count == registrations.Count || Save(live);
        });
        return live;
    }

    /// <summary>
    ///     Removes the current instance from the registry.
    /// </summary>
    /// <param name="instanceId">The unique identifier of the instance</param>
    public void Unregister(Guid instanceId)
    {
        // Stop refreshing the entry before removing it
        StopHeartbeat();
        if (!File.Exists(filePath)) return;
        WithMutexLock(() =>
        {
            var registrations = Load();
            if (registrations is null) return false;

            // Skip the write when the instance is not registered; otherwise save the remaining entries
            return registrations.RemoveAll(x => x.InstanceId == instanceId) == 0
                   || Save(registrations);
        });
    }

    /// <summary>
    ///     Refreshes the registration while the instance runs, so another launch does not
    ///     treat a long-running instance as stale and self-join a separate cluster.
    /// </summary>
    /// <param name="instanceId">The unique identifier of the instance</param>
    private void StartHeartbeat(Guid instanceId)
    {
        // Ensure at most one timer is running
        StopHeartbeat();
        // Refresh the registration at a fixed interval while the instance is alive
        heartbeat = new Timer(_ => Heartbeat(instanceId), null, HeartbeatInterval, HeartbeatInterval);
    }

    /// <summary>
    ///     Stops and releases the heartbeat timer.
    /// </summary>
    private void StopHeartbeat()
    {
        // Atomically detach the timer so it is disposed exactly once
        Interlocked.Exchange(ref heartbeat, null)?.Dispose();
    }

    /// <summary>
    ///     Refreshes the timestamp of one registration under the cross-process lock.
    /// </summary>
    /// <param name="instanceId">The unique identifier of the instance to refresh</param>
    private void Heartbeat(Guid instanceId)
    {
        // Nothing to refresh when the registry file disappeared
        if (!File.Exists(filePath)) return;
        WithMutexLock(() =>
        {
            var registrations = Load();
            if (registrations is null) return false;

            // Locate the entry of this instance; skip saving when it is gone
            var index = registrations.FindIndex(x => x.InstanceId == instanceId);
            if (index < 0) return true;

            // Stamp the registration with the current time and persist the registry
            registrations[index] = registrations[index] with { UpdatedAtUtc = DateTime.UtcNow };
            return Save(registrations);
        });
    }

    /// <summary>
    ///     Runs a registry mutation while holding the cross-process lock, and reports whether it ran.
    /// </summary>
    /// <param name="operation">The mutation to run under the lock</param>
    /// <returns>True when the lock was acquired and the mutation completed, false otherwise</returns>
    private bool WithMutexLock(Func<bool> operation)
    {
        // Open the named mutex shared by every application process
        using var mutex = new Mutex(false, mutexName);
        var acquired = false;
        try
        {
            try
            {
                // Wait at most three seconds so a hung peer cannot block the caller indefinitely
                acquired = mutex.WaitOne(TimeSpan.FromSeconds(3));
            }
            catch (AbandonedMutexException)
            {
                // The previous owner died without releasing the mutex; ownership was still granted
                acquired = true;
            }

            // Run the mutation only when the lock was acquired
            return acquired && operation();
        }
        finally
        {
            // Release the lock only when this call actually owns it
            if (acquired) mutex.ReleaseMutex();
        }
    }

    /// <summary>
    ///     Reads the registry, or returns null when it exists but cannot be read.
    /// </summary>
    /// <returns>The registrations read from disk, or null when the file could not be read</returns>
    private List<InstanceRegistration>? Load()
    {
        try
        {
            // A missing file is treated as an empty registry
            if (!File.Exists(filePath)) return [];
            var json = File.ReadAllText(filePath);
            // Treat a null JSON document as an empty registry
            return JsonSerializer.Deserialize<List<InstanceRegistration>>(json) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Signal to the caller that the registry could not be read
            Log.Warning(ex, "Failed to read the cluster instance registry");
            return null;
        }
    }

    /// <summary>
    ///     Writes the registry, or returns false when it could not be persisted.
    /// </summary>
    /// <param name="registrations">The registrations to persist</param>
    /// <returns>True when the registry was written, false otherwise</returns>
    private bool Save(IReadOnlyCollection<InstanceRegistration> registrations)
    {
        try
        {
            // Write to a temporary file first so readers never observe a partial registry
            var temporary = filePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(registrations));
            // Atomically replace the live registry with the completed file
            File.Move(temporary, filePath, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Report the failure to the caller instead of throwing from a background operation
            Log.Warning(ex, "Failed to write the cluster instance registry");
            return false;
        }
    }

    /// <summary>
    ///     Determines whether a registration is recent enough and its process is still running.
    /// </summary>
    /// <param name="registration">The registration to check</param>
    /// <returns>True when the corresponding instance is live, false otherwise</returns>
    private static bool IsAlive(InstanceRegistration registration)
    {
        // Treat a registration that stopped heartbeating as stale
        if (DateTime.UtcNow - registration.UpdatedAtUtc > StaleAfter) return false;
        try
        {
            // The process still exists, so check whether it has not yet exited
            using var process = Process.GetProcessById(registration.ProcessId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            // No process with this identifier is running
            return false;
        }
        catch (InvalidOperationException)
        {
            // The process exited before its state could be inspected
            return false;
        }
    }
}