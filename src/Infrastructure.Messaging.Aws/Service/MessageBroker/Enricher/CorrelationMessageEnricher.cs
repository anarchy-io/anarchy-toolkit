using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using CorrelationIdMessageEnricher = Anarchy.Toolkit.Infrastructure.CorrelationId.Service.MessageBroker.Enricher.CorrelationMessageEnricher;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Enricher;

/// <summary>Compatibility forwarder for the correlation-id package's message enricher.</summary>
/// <remarks>Use <see cref="Anarchy.Toolkit.Infrastructure.CorrelationId.Service.MessageBroker.Enricher.CorrelationMessageEnricher"/> instead.</remarks>
/// <param name="options">The correlation options supplying the attribute names.</param>
[Obsolete("Use Anarchy.Toolkit.Infrastructure.CorrelationId.Service.MessageBroker.Enricher.CorrelationMessageEnricher instead.")]
public sealed class CorrelationMessageEnricher(CorrelationIdOptions options) : IOutboundMessageEnricher
{
    private readonly CorrelationIdMessageEnricher inner = new(options);

    /// <inheritdoc/>
    public OutboundMessage Enrich(OutboundMessage message) => inner.Enrich(message);
}
