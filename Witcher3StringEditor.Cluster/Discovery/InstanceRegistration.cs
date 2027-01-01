namespace Witcher3StringEditor.Cluster.Discovery;

/// <summary>
///     Metadata describing one running instance of the application.
/// </summary>
/// <param name="InstanceId">The unique identifier of the instance</param>
/// <param name="Address">The endpoint peers use to reach the instance</param>
/// <param name="ProcessId">The operating-system process identifier</param>
/// <param name="UpdatedAtUtc">The time of the last registration heartbeat</param>
public sealed record InstanceRegistration(
    Guid InstanceId,
    string Address,
    int ProcessId,
    DateTime UpdatedAtUtc);