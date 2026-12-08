using Anarchy.Toolkit.Testing.Core.Events.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Events.Fixture;

public sealed class DomainEventEnvelopeFixtureTest
{
    [Fact]
    public void Build_WithDefaults_CreatesFreshValidEnvelopes()
    {
        var fixture = new DomainEventEnvelopeFixture();

        var first = fixture.Build();
        var second = fixture.Build();

        first.AggregateType.Should().Be("test-aggregate");
        first.Subject.Should().NotBeNullOrWhiteSpace();
        first.Subject.Should().NotBe(second.Subject);
        first.Type.Should().Be("test-event");
        first.Data.Should().BeNull();
        first.CustomAttributes.Should().BeEmpty();
    }

    [Fact]
    public void Build_WithScenarioValues_UsesThemAndSnapshotsAttributes()
    {
        var attributes = new Dictionary<string, string> { ["source"] = "fixture" };
        var payload = new { OrderId = "order-42" };
        var time = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

        var result = new DomainEventEnvelopeFixture().Build(
            "orders",
            "order-42",
            "order-created",
            payload,
            time,
            attributes);

        attributes["source"] = "changed";

        result.AggregateType.Should().Be("orders");
        result.Subject.Should().Be("order-42");
        result.Type.Should().Be("order-created");
        result.Data.Should().BeSameAs(payload);
        result.Time.Should().Be(time);
        result.CustomAttributes["source"].Should().Be("fixture");
    }
}
