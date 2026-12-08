using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Testing.Core.Health.Fake;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Health.Fake;

public sealed class HealthCheckFakeTest
{
    [Fact]
    public async Task RunAsync_ReturnsTheConfiguredOutcome()
    {
        var outcome = new HealthCheckOutcome("orders", HealthCheckResult.Failed, TimeSpan.FromMilliseconds(7));
        var fake = new HealthCheckFake(outcome);

        var result = await fake.RunAsync();

        result.Should().BeSameAs(outcome);
    }

    [Fact]
    public async Task RunAsync_WhenCancelled_PropagatesCancellation()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var fake = new HealthCheckFake("orders");

        var act = () => fake.RunAsync(source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
