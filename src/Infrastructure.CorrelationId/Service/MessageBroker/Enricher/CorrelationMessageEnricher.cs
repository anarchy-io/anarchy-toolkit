using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;

namespace Anarchy.Toolkit.Infrastructure.CorrelationId.Service.MessageBroker.Enricher;

/// <summary>
/// Opt-in <see cref="IOutboundMessageEnricher"/> that writes the ambient <see cref="CorrelationContext"/> ids to the
/// <see cref="CorrelationIdOptions.CorrelationIdAttributeName"/> and <see cref="CorrelationIdOptions.AttemptIdAttributeName"/>
/// message attributes.
/// </summary>
/// <remarks>
/// Not registered by default; add it with <c>AddCorrelationMessageEnricher()</c>. An attribute the caller already set
/// is kept, and an empty ambient id adds nothing. Once registered it runs for every Toolkit publisher in the container,
/// Kafka included.
/// </remarks>
/// <param name="options">The correlation options supplying the attribute names.</param>
public sealed class CorrelationMessageEnricher(CorrelationIdOptions options) : IOutboundMessageEnricher
{
    /// <inheritdoc/>
    public OutboundMessage Enrich(OutboundMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return message
            .WithAttributeIfMissing(options.CorrelationIdAttributeName, CorrelationContext.CorrelationId)
            .WithAttributeIfMissing(options.AttemptIdAttributeName, CorrelationContext.AttemptId);
    }
}
