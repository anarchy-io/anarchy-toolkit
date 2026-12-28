namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;

/// <summary>
/// Thrown when the "after" callback of a batch publication fails although no attempted chunk failed to publish.
/// </summary>
/// <remarks>
/// Deliberately not a broker or external dependency failure, so retry policies for those do not publish the messages again.
/// </remarks>
/// <param name="publishedMessageCount">The number of messages in the chunks that were sent.</param>
/// <param name="innerException">The callback failure, or an <see cref="AggregateException"/> when several callbacks failed.</param>
public class MessageBatchCallbackException(int publishedMessageCount, Exception innerException)
    : Exception($"The after callback failed; {publishedMessageCount} outbound message(s) were already published", innerException)
{
    /// <summary>
    /// Gets the number of messages in the chunks that were sent. It is lower than the number of messages passed when the
    /// failure stopped publishing before the remaining chunks.
    /// </summary>
    public int PublishedMessageCount { get; } = publishedMessageCount;
}
