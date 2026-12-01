using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Messaging.Kafka.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Messaging.Kafka.Service.MessageBroker;
using AwesomeAssertions;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Kafka.Service.MessageBroker;

public class KafkaMessageBrokerPublisherEnricherTest
{
    [Fact]
    public async Task PublishAsync_RunsEnrichersInRegistrationOrderBeforeMapping()
    {
        var producer = new Mock<IProducer<string, string>>();
        Message<string, string>? sent = null;
        producer.Setup(p => p.ProduceAsync(It.IsAny<string>(), It.IsAny<Message<string, string>>(), It.IsAny<CancellationToken>()))
            .Callback((string _, Message<string, string> message, CancellationToken _) => sent = message)
            .ReturnsAsync(new DeliveryResult<string, string>());
        var publisher = new KafkaMessageBrokerPublisher(producer.Object, AppTelemetry.Null,
            [new SetEnricher("order", "first"), new SetEnricher("order", "second")]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", "body"), TestContext.Current.CancellationToken);

        var header = sent!.Headers.Single(h => h.Key == "order");
        Encoding.UTF8.GetString(header.GetValueBytes()).Should().Be("second");
    }

    [Fact]
    public async Task PublishAsync_WithTheCorrelationEnricherRegistered_CarriesTheCorrelationHeaders()
    {
        var producer = new Mock<IProducer<string, string>>();
        Message<string, string>? sent = null;
        producer.Setup(p => p.ProduceAsync(It.IsAny<string>(), It.IsAny<Message<string, string>>(), It.IsAny<CancellationToken>()))
            .Callback((string _, Message<string, string> message, CancellationToken _) => sent = message)
            .ReturnsAsync(new DeliveryResult<string, string>());
        await using var provider = new ServiceCollection()
            .AddSingleton(AppTelemetry.Null)
            .AddSingleton(producer.Object)
            .AddSingleton(new CorrelationIdOptions { CorrelationIdAttributeName = "x-correlation", AttemptIdAttributeName = "x-attempt" })
            .AddCorrelationMessageEnricher()
            .AddKafkaMessageBroker(new ProducerConfig())
            .BuildServiceProvider();

        CorrelationContext.SetCorrelationValues("correlation-1", "attempt-1");
        try
        {
            await provider.GetRequiredService<IMessageBrokerPublisher>()
                .PublishAsync(new OutboundMessage("id", "orders", "body"), TestContext.Current.CancellationToken);
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }

        string Header(string key) => Encoding.UTF8.GetString(sent!.Headers.Single(h => h.Key == key).GetValueBytes());
        Header("x-correlation").Should().Be("correlation-1");
        Header("x-attempt").Should().Be("attempt-1");
    }

    private sealed class SetEnricher(string name, string value) : IOutboundMessageEnricher
    {
        public OutboundMessage Enrich(OutboundMessage message) =>
            message.WithAttributes(new Dictionary<string, string>(message.Attributes) { [name] = value });
    }
}
