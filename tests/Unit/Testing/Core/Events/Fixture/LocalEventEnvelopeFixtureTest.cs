using Anarchy.Toolkit.Testing.Core.Events.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Events.Fixture;

public sealed class LocalEventEnvelopeFixtureTest
{
    [Fact]
    public void Build_WithDefaults_CreatesFreshEnvelopes()
    {
        var fixture = new LocalEventEnvelopeFixture();

        var first = fixture.Build();
        var second = fixture.Build();

        first.Should().NotBeSameAs(second);
        first.EventMoment.Should().NotBe(default);
        first.EventSource.Should().BeNull();
    }

    [Fact]
    public void Build_WithScenarioValues_UsesThem()
    {
        var time = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

        var result = new LocalEventEnvelopeFixture().Build("order-service", time);

        result.EventSource.Should().Be("order-service");
        result.EventMoment.Should().Be(time);
    }
}
