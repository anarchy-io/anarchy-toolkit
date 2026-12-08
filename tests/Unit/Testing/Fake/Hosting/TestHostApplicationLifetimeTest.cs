using Anarchy.Toolkit.Testing.Fake.Hosting;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Fake.Hosting;

public sealed class TestHostApplicationLifetimeTest
{
    [Fact]
    public void LifecycleSignals_CancelTheirTokensAndTrackStopRequests()
    {
        using var lifetime = new TestHostApplicationLifetime();

        lifetime.ApplicationStarted.IsCancellationRequested.Should().BeFalse();
        lifetime.ApplicationStopping.IsCancellationRequested.Should().BeFalse();
        lifetime.ApplicationStopped.IsCancellationRequested.Should().BeFalse();

        lifetime.SignalStarted();
        lifetime.StopApplication();
        lifetime.SignalStopped();

        lifetime.ApplicationStarted.IsCancellationRequested.Should().BeTrue();
        lifetime.ApplicationStopping.IsCancellationRequested.Should().BeTrue();
        lifetime.ApplicationStopped.IsCancellationRequested.Should().BeTrue();
        lifetime.StopApplicationCallCount.Should().Be(1);
    }
}
