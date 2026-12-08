using Anarchy.Toolkit.Testing.Kafka.Mock.MessageBroker;
using AwesomeAssertions;
using Confluent.Kafka;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Kafka.Mock.MessageBroker;

public sealed class KafkaProducerMockerTest
{
    [Fact]
    public async Task Mock_RecordsAttemptAndForwardsTheConfiguredOutcome()
    {
        var message = new Message<string, string> { Key = "order-42", Value = "payload" };
        var cancellationToken = new CancellationToken(canceled: true);
        var result = new DeliveryResult<string, string>();
        string? callbackTopic = null;
        Message<string, string>? callbackMessage = null;
        CancellationToken callbackToken = default;
        var mocker = new KafkaProducerMocker((topic, producedMessage, token) => {
            callbackTopic = topic;
            callbackMessage = producedMessage;
            callbackToken = token;
            return Task.FromResult(result);
        });

        var actual = await mocker.Mock.Object.ProduceAsync("orders", message, cancellationToken);

        actual.Should().BeSameAs(result);
        callbackTopic.Should().Be("orders");
        callbackMessage.Should().BeSameAs(message);
        callbackToken.Should().Be(cancellationToken);
        var recorded = mocker.ProducedRecords.Should().ContainSingle().Which;
        recorded.Topic.Should().Be("orders");
        recorded.Message.Should().BeSameAs(message);
        recorded.CancellationToken.Should().Be(cancellationToken);
    }

    [Fact]
    public async Task Mock_WhenConfiguredFailureOccurs_RecordsAttemptAndPropagatesFailure()
    {
        var failure = new InvalidOperationException("producer unavailable");
        var mocker = new KafkaProducerMocker((_, _, _) => Task.FromException<DeliveryResult<string, string>>(failure));

        var act = () => mocker.Mock.Object.ProduceAsync(
            "orders",
            new Message<string, string> { Key = "order-42", Value = "payload" },
            CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        mocker.ProducedRecords.Should().ContainSingle();
    }
}
