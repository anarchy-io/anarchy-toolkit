using Anarchy.Toolkit.Core.Events.Envelopes;

namespace Anarchy.Toolkit.Testing.Core.Events.Fixture;

/// <summary>
/// Builds generic persisted domain-event envelopes without consumer-specific event types or payload schemas.
/// </summary>
public sealed class PersistedDomainEventFixture
{
    /// <summary>
    /// Builds a persisted domain event with caller-supplied payload data and generic identifiers.
    /// </summary>
    /// <param name="id">The storage-assigned identifier relevant to the scenario.</param>
    /// <param name="aggregateType">The aggregate type, or <see langword="null"/> to use <c>test-aggregate</c>.</param>
    /// <param name="subject">The aggregate identifier, or <see langword="null"/> to generate one.</param>
    /// <param name="type">The event type, or <see langword="null"/> to use <c>test-event</c>.</param>
    /// <param name="data">Optional caller-owned payload data.</param>
    /// <param name="time">Optional event time; when omitted, the contract supplies its current-time default.</param>
    /// <param name="customAttributes">Optional event metadata. The envelope takes a read-only snapshot.</param>
    /// <returns>A new persisted domain event.</returns>
    public PersistedDomainEvent Build(
        long id,
        string? aggregateType = null,
        string? subject = null,
        string? type = null,
        object? data = null,
        DateTimeOffset? time = null,
        IReadOnlyDictionary<string, string>? customAttributes = null)
    {
        return new PersistedDomainEvent(
            id,
            aggregateType ?? "test-aggregate",
            subject ?? Guid.NewGuid().ToString("N"),
            type ?? "test-event",
            data,
            time,
            customAttributes);
    }
}
