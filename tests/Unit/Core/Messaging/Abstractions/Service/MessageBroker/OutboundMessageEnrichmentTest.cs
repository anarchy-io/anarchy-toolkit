using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Core.Messaging.Abstractions.Service.MessageBroker;

public class OutboundMessageEnrichmentTest
{
    [Fact]
    public void Apply_RunsEnrichersInOrder_AndKeepsTheMessageFields()
    {
        var message = new OutboundMessage("id", "orders", "body", "partition", "dedup",
            new Dictionary<string, string> { ["existing"] = "value" });
        IOutboundMessageEnricher[] enrichers = [
            new AppendEnricher("first"),
            new AppendEnricher("second")
        ];

        var result = OutboundMessageEnrichment.Apply(enrichers, message);

        result.Attributes["order"].Should().Be("first,second");
        result.Attributes["existing"].Should().Be("value");
        result.Id.Should().Be("id");
        result.Destination.Should().Be("orders");
        result.Message.Should().Be("body");
        result.PartitionKey.Should().Be("partition");
        result.DeduplicationId.Should().Be("dedup");
    }

    [Fact]
    public void Apply_WhenNoEnrichers_ReturnsTheSameMessage()
    {
        var message = new OutboundMessage("id", "orders", "body");

        OutboundMessageEnrichment.Apply(null, message).Should().BeSameAs(message);
        OutboundMessageEnrichment.Apply([], message).Should().BeSameAs(message);
    }

    [Fact]
    public void WithAttributeIfMissing_KeepsCallerValuesAndSkipsEmptyValues()
    {
        var message = new OutboundMessage("id", "orders", "body",
            attributes: new Dictionary<string, string> { ["CorrelationId"] = "caller" });

        message.WithAttributeIfMissing("CorrelationId", "ambient").Should().BeSameAs(message);
        message.WithAttributeIfMissing("AttemptId", null).Should().BeSameAs(message);
        message.WithAttributeIfMissing("AttemptId", "attempt").Attributes["AttemptId"].Should().Be("attempt");
    }

    private sealed class AppendEnricher(string name) : IOutboundMessageEnricher
    {
        public OutboundMessage Enrich(OutboundMessage message)
        {
            var attributes = new Dictionary<string, string>(message.Attributes)
            {
                ["order"] = message.Attributes.TryGetValue("order", out var order) ? $"{order},{name}" : name
            };
            return message.WithAttributes(attributes);
        }
    }
}
