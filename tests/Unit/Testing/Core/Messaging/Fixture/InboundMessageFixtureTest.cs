using Anarchy.Toolkit.Testing.Core.Messaging.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Messaging.Fixture;

public sealed class InboundMessageFixtureTest
{
    [Fact]
    public void Build_WithDefaults_CreatesFreshValidMessages()
    {
        var fixture = new InboundMessageFixture();

        var first = fixture.Build();
        var second = fixture.Build();

        first.Id.Should().NotBeNullOrWhiteSpace();
        first.BrokerReference.Should().NotBeNullOrWhiteSpace();
        first.Id.Should().NotBe(second.Id);
        first.BrokerReference.Should().NotBe(second.BrokerReference);
        first.Message.Should().Be("{}");
        first.Source.Should().Be("test-source");
        first.PartitionKey.Should().BeNull();
        first.Attributes.Should().BeEmpty();
    }

    [Fact]
    public void Build_WithScenarioValues_UsesThemAndSnapshotsAttributes()
    {
        var attributes = new Dictionary<string, string> { ["trace"] = "trace-1" };

        var result = new InboundMessageFixture().Build(
            "message-1",
            "broker-reference-1",
            "{\"orderId\":42}",
            "orders",
            "customer-42",
            attributes);

        attributes["trace"] = "changed";

        result.Id.Should().Be("message-1");
        result.BrokerReference.Should().Be("broker-reference-1");
        result.Message.Should().Be("{\"orderId\":42}");
        result.Source.Should().Be("orders");
        result.PartitionKey.Should().Be("customer-42");
        result.Attributes["trace"].Should().Be("trace-1");
    }
}
