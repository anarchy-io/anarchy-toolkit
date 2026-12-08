using Anarchy.Toolkit.Testing.Core.Events.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Events.Fixture;

public sealed class PersistedDomainEventFixtureTest
{
    [Fact]
    public void Build_WithGenericDefaults_UsesExplicitStorageId()
    {
        var result = new PersistedDomainEventFixture().Build(1);

        result.Id.Should().Be(1);
        result.AggregateType.Should().Be("test-aggregate");
        result.Subject.Should().NotBeNullOrWhiteSpace();
        result.Type.Should().Be("test-event");
        result.Data.Should().BeNull();
    }

    [Fact]
    public void Build_WithScenarioValues_UsesThem()
    {
        var result = new PersistedDomainEventFixture().Build(
            42,
            "orders",
            "order-42",
            "order-created",
            new { OrderId = "order-42" });

        result.Id.Should().Be(42);
        result.AggregateType.Should().Be("orders");
        result.Subject.Should().Be("order-42");
        result.Type.Should().Be("order-created");
        result.Data.Should().NotBeNull();
    }
}
