using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;

namespace Anarchy.Toolkit.Testing.Core.Messaging.Fixture;

/// <summary>
/// Builds valid broker-neutral inbound messages for tests.
/// </summary>
public sealed class InboundMessageFixture
{
    /// <summary>
    /// Builds a fresh inbound message, using generated identifiers and a minimal JSON body for omitted values.
    /// </summary>
    /// <param name="id">The message identifier, or <see langword="null"/> to generate one.</param>
    /// <param name="brokerReference">The opaque broker reference, or <see langword="null"/> to generate one.</param>
    /// <param name="message">The message body, or <see langword="null"/> to use <c>{}</c>.</param>
    /// <param name="source">The queue or topic name, or <see langword="null"/> to use <c>test-source</c>.</param>
    /// <param name="partitionKey">An optional partition key.</param>
    /// <param name="attributes">Optional message attributes. The message takes its own read-only snapshot.</param>
    /// <returns>A new valid inbound message.</returns>
    public InboundMessage Build(
        string? id = null,
        string? brokerReference = null,
        string? message = null,
        string? source = null,
        string? partitionKey = null,
        IReadOnlyDictionary<string, string>? attributes = null)
    {
        return new InboundMessage(
            id ?? Guid.NewGuid().ToString("N"),
            brokerReference ?? Guid.NewGuid().ToString("N"),
            message ?? "{}",
            source ?? "test-source",
            partitionKey,
            attributes);
    }
}
