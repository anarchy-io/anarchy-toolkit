using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;

namespace Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;

/// <summary>
/// Adds data, usually attributes, to an <see cref="OutboundMessage"/> before a publisher sends it.
/// </summary>
/// <remarks>
/// <para>
/// The Toolkit's SNS, SQS and Kafka publishers resolve every registered enricher and run them in registration order
/// before they build the transport request, so attributes added here count towards the AWS size limit and the
/// compression decision. Register enrichers with
/// <c>services.TryAddEnumerable(ServiceDescriptor.Singleton&lt;IOutboundMessageEnricher, MyEnricher&gt;())</c>.
/// </para>
/// <para>
/// No enricher is registered by default. Return the message unchanged when there is nothing to add; prefer keeping an
/// attribute the caller set explicitly over overwriting it.
/// </para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// public sealed class TenantEnricher(ITenantContext tenant) : IOutboundMessageEnricher
/// {
///     public OutboundMessage Enrich(OutboundMessage message) =>
///         message.WithAttributeIfMissing("tenant", tenant.Id);
/// }
/// </code>
/// </example>
public interface IOutboundMessageEnricher
{
    /// <summary>Returns the message to publish, enriched as needed.</summary>
    /// <param name="message">The message produced by the caller or by the previous enricher.</param>
    /// <returns>The enriched message, or <paramref name="message"/> when nothing changes.</returns>
    OutboundMessage Enrich(OutboundMessage message);
}
