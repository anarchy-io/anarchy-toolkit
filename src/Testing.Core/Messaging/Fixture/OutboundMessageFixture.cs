using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;

namespace Anarchy.Toolkit.Testing.Core.Messaging.Fixture;

/// <summary>
/// Builds valid broker-neutral outbound messages for tests.
/// </summary>
public sealed class OutboundMessageFixture
{
    /// <summary>
    /// Builds a fresh outbound message, using a generated identifier and a minimal JSON body for omitted values.
    /// </summary>
    /// <param name="id">The message identifier, or <see langword="null"/> to generate one.</param>
    /// <param name="destination">The queue or topic name, or <see langword="null"/> to use <c>test-destination</c>.</param>
    /// <param name="message">The message body, or <see langword="null"/> to use <c>{}</c>.</param>
    /// <param name="partitionKey">An optional partition key.</param>
    /// <param name="deduplicationId">An optional transport-specific deduplication identifier.</param>
    /// <param name="attributes">Optional message attributes. The message takes its own read-only snapshot.</param>
    /// <returns>A new valid outbound message.</returns>
    public OutboundMessage Build(
        string? id = null,
        string? destination = null,
        string? message = null,
        string? partitionKey = null,
        string? deduplicationId = null,
        IReadOnlyDictionary<string, string>? attributes = null)
    {
        return new OutboundMessage(
            id ?? Guid.NewGuid().ToString("N"),
            destination ?? "test-destination",
            message ?? "{}",
            partitionKey,
            deduplicationId,
            attributes);
    }
}
