using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;

namespace Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;

/// <summary>Helpers for <see cref="IOutboundMessageEnricher"/> implementations and the publishers that run them.</summary>
public static class OutboundMessageEnrichment
{
    /// <summary>Runs <paramref name="enrichers"/> on <paramref name="message"/> in order.</summary>
    /// <param name="enrichers">The enrichers, or <see langword="null"/> for none.</param>
    /// <param name="message">The message to enrich.</param>
    /// <returns>The message returned by the last enricher, or <paramref name="message"/> when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
    /// <exception cref="InvalidOperationException">An enricher returned <see langword="null"/>.</exception>
    public static OutboundMessage Apply(IEnumerable<IOutboundMessageEnricher>? enrichers, OutboundMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (enrichers is null)
        {
            return message;
        }

        var result = message;
        foreach (var enricher in enrichers)
        {
            result = enricher.Enrich(result)
                ?? throw new InvalidOperationException($"{enricher.GetType().Name} returned no message.");
        }

        return result;
    }

    /// <summary>
    /// Returns a copy of <paramref name="message"/> with the attribute added, unless the message already carries a
    /// non-empty value for <paramref name="name"/> or <paramref name="value"/> is null or empty.
    /// </summary>
    /// <param name="message">The source message.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>The enriched copy, or <paramref name="message"/> when nothing changes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null, empty or whitespace.</exception>
    public static OutboundMessage WithAttributeIfMissing(this OutboundMessage message, string name, string? value)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (string.IsNullOrEmpty(value)
            || (message.Attributes.TryGetValue(name, out var existing) && !string.IsNullOrEmpty(existing)))
        {
            return message;
        }

        var attributes = new Dictionary<string, string>(message.Attributes, StringComparer.Ordinal) { [name] = value };

        return message.WithAttributes(attributes);
    }

    /// <summary>Returns a copy of <paramref name="message"/> whose attributes are <paramref name="attributes"/>.</summary>
    /// <param name="message">The source message.</param>
    /// <param name="attributes">The attributes of the copy.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> or <paramref name="attributes"/> is null.</exception>
    public static OutboundMessage WithAttributes(this OutboundMessage message,
                                                 IReadOnlyDictionary<string, string> attributes)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(attributes);

        return new OutboundMessage(message.Id, message.Destination, message.Message, message.PartitionKey,
            message.DeduplicationId, attributes);
    }
}
