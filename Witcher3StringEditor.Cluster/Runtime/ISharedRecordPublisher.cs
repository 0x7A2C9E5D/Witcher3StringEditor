using Witcher3StringEditor.Cluster.Records;

namespace Witcher3StringEditor.Cluster.Runtime;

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
