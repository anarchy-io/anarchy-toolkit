using Anarchy.Toolkit.Core.Events.Envelopes;

namespace Anarchy.Toolkit.Testing.Core.Events.Fixture;

/// <summary>
/// Builds generic domain-event envelopes without imposing consumer-specific event types or payload schemas.
/// </summary>
public sealed class DomainEventEnvelopeFixture
{
    /// <summary>
    /// Builds a valid domain-event envelope with generic identifiers and caller-supplied payload data.
    /// </summary>
    /// <param name="aggregateType">The aggregate type, or <see langword="null"/> to use <c>test-aggregate</c>.</param>
    /// <param name="subject">The aggregate identifier, or <see langword="null"/> to generate one.</param>
    /// <param name="type">The event type, or <see langword="null"/> to use <c>test-event</c>.</param>
    /// <param name="data">Optional caller-owned payload data.</param>
    /// <param name="time">Optional event time; when omitted, the contract supplies its current-time default.</param>
    /// <param name="customAttributes">Optional event metadata. The envelope takes a read-only snapshot.</param>
    /// <returns>A new domain-event envelope.</returns>
    public DomainEventEnvelope Build(
        string? aggregateType = null,
        string? subject = null,
        string? type = null,
        object? data = null,
        DateTimeOffset? time = null,
        IReadOnlyDictionary<string, string>? customAttributes = null)
    {
        return new DomainEventEnvelope(
            aggregateType ?? "test-aggregate",
            subject ?? Guid.NewGuid().ToString("N"),
            type ?? "test-event",
            data,
            time,
            customAttributes);
    }
}
