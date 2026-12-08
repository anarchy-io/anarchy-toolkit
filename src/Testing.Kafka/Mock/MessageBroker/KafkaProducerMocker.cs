using Confluent.Kafka;
using Moq;
using System.Collections.Concurrent;

namespace Anarchy.Toolkit.Testing.Kafka.Mock.MessageBroker;

/// <summary>
/// Creates a Moq Kafka producer that records producer call attempts and can delegate their outcomes.
/// </summary>
/// <remarks>
/// The mock never connects to Kafka or proves delivery. Its default <c>ProduceAsync</c> setup records the
/// topic, message and token, then returns an empty successful result. Supply a callback to
/// configure a failure, cancellation or scenario-specific delivery result.
/// </remarks>
public sealed class KafkaProducerMocker
{
    private readonly ConcurrentQueue<(string Topic, Message<string, string> Message, CancellationToken CancellationToken)> _producedRecords = new();

    /// <summary>
    /// Creates a configured mock producer.
    /// </summary>
    /// <param name="produceAsync">Optional callback for each produce attempt; it receives the exact topic, message and token.</param>
    public KafkaProducerMocker(
        Func<string, Message<string, string>, CancellationToken, Task<DeliveryResult<string, string>>>? produceAsync = null)
    {
        Mock = new Mock<IProducer<string, string>>();
        Mock.Setup(producer => producer.ProduceAsync(
                It.IsAny<string>(), It.IsAny<Message<string, string>>(), It.IsAny<CancellationToken>()))
            .Returns((string topic, Message<string, string> message, CancellationToken cancellationToken) => {
                _producedRecords.Enqueue((topic, message, cancellationToken));
                return produceAsync?.Invoke(topic, message, cancellationToken)
                       ?? Task.FromResult(new DeliveryResult<string, string>());
            });
    }

    /// <summary>The configured mock, available for scenario-specific setup and verification.</summary>
    public Mock<IProducer<string, string>> Mock { get; }

    /// <summary>A snapshot of recorded produce attempts in the order observed by the mock.</summary>
    public IReadOnlyList<(string Topic, Message<string, string> Message, CancellationToken CancellationToken)> ProducedRecords =>
        _producedRecords.ToArray();
}
