using Anarchy.Toolkit.Core.Events.Local;

namespace Anarchy.Toolkit.Testing.Core.Events.Fixture;

/// <summary>
/// Builds fresh instances of the generic in-process event envelope.
/// </summary>
public sealed class LocalEventEnvelopeFixture
{
    /// <summary>
    /// Builds a new local event envelope with optional source and timestamp overrides.
    /// </summary>
    /// <param name="eventSource">Optional description of the source that raised the event.</param>
    /// <param name="eventMoment">Optional UTC event time; when omitted, the contract supplies its current-time default.</param>
    /// <returns>A new local event envelope.</returns>
    public LocalEventEnvelope Build(string? eventSource = null, DateTimeOffset? eventMoment = null)
    {
        return new LocalEventEnvelope
        {
            EventSource = eventSource,
            EventMoment = eventMoment ?? DateTimeOffset.UtcNow
        };
    }
}
