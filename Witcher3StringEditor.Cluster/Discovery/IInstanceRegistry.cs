namespace Witcher3StringEditor.Cluster.Discovery;

/// <summary>
///     Maintains a metadata-only registry of running instances so that new processes can find
///     peers to join. No application records are ever written to this registry.
/// </summary>
public interface IInstanceRegistry : IDisposable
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
