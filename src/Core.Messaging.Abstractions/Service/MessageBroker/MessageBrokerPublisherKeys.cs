namespace Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;

/// <summary>
/// Service keys of the keyed <see cref="IMessageBrokerPublisher"/> registrations made by the Toolkit's transports.
/// </summary>
/// <example>
/// <code language="csharp">
/// public class OrderNotifier([FromKeyedServices(MessageBrokerPublisherKeys.Topic)] IMessageBrokerPublisher publisher);
/// </code>
/// </example>
public static class MessageBrokerPublisherKeys
{
    /// <summary>The AWS SNS publisher: <c>topic</c>.</summary>
    public const string Topic = "topic";

    /// <summary>The AWS SQS publisher: <c>queue</c>.</summary>
    public const string Queue = "queue";

    /// <summary>The Kafka publisher: <c>kafka</c>.</summary>
    public const string Kafka = "kafka";
}
