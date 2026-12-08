using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Messaging.Kafka.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Messaging.Kafka.Service.MessageBroker;
using Anarchy.Toolkit.Testing.Kafka.Mock.MessageBroker;
using AwesomeAssertions;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Kafka.Service.MessageBroker;

public class KafkaMessageBrokerPublisherEnricherTest
{
    [Fact]
    public async Task PublishAsync_RunsEnrichersInRegistrationOrderBeforeMapping()
    {
        var producer = new KafkaProducerMocker();
        var publisher = new KafkaMessageBrokerPublisher(producer.Mock.Object, AppTelemetry.Null,
            [new SetEnricher("order", "first"), new SetEnricher("order", "second")]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", "body"), TestContext.Current.CancellationToken);

        var header = producer.ProducedRecords.Single().Message.Headers.Single(h => h.Key == "order");
        Encoding.UTF8.GetString(header.GetValueBytes()).Should().Be("second");
    }

    [Fact]
    public async Task PublishAsync_WithTheCorrelationEnricherRegistered_CarriesTheCorrelationHeaders()
    {
        var producer = new KafkaProducerMocker();
        await using var provider = new ServiceCollection()
            .AddSingleton(AppTelemetry.Null)
            .AddSingleton(producer.Mock.Object)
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

        var sent = producer.ProducedRecords.Single().Message;
        string Header(string key) => Encoding.UTF8.GetString(sent.Headers.Single(h => h.Key == key).GetValueBytes());
        Header("x-correlation").Should().Be("correlation-1");
        Header("x-attempt").Should().Be("attempt-1");
    }

    private sealed class SetEnricher(string name, string value) : IOutboundMessageEnricher
    {
        public OutboundMessage Enrich(OutboundMessage message) =>
            message.WithAttributes(new Dictionary<string, string>(message.Attributes) { [name] = value });
    }
}
