using Anarchy.Toolkit.Testing.Core.Messaging.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Messaging.Fixture;

public sealed class OutboundMessageFixtureTest
{
    [Fact]
    public void Build_WithDefaults_CreatesFreshValidMessages()
    {
        var fixture = new OutboundMessageFixture();

        var first = fixture.Build();
        var second = fixture.Build();

        first.Id.Should().NotBeNullOrWhiteSpace();
        first.Id.Should().NotBe(second.Id);
        first.Destination.Should().Be("test-destination");
        first.Message.Should().Be("{}");
        first.PartitionKey.Should().BeNull();
        first.DeduplicationId.Should().BeNull();
        first.Attributes.Should().BeEmpty();
    }

    [Fact]
    public void Build_WithScenarioValues_UsesThemAndSnapshotsAttributes()
    {
        var attributes = new Dictionary<string, string> { ["trace"] = "trace-1" };

        var result = new OutboundMessageFixture().Build(
            "message-1",
            "orders",
            "{\"orderId\":42}",
            "customer-42",
            "operation-42",
            attributes);

        attributes["trace"] = "changed";

        result.Id.Should().Be("message-1");
        result.Destination.Should().Be("orders");
        result.Message.Should().Be("{\"orderId\":42}");
        result.PartitionKey.Should().Be("customer-42");
        result.DeduplicationId.Should().Be("operation-42");
        result.Attributes["trace"].Should().Be("trace-1");
    }
}
