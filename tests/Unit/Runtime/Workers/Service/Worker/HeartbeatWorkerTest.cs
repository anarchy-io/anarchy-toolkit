using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Service.Worker;

public sealed class HeartbeatWorkerTest : IDisposable
{
    private const string MetricName = "heartbeat_worker.run_iteration_async.heartbeat";
    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public void HeartbeatOptions_Defaults()
    {
        var options = new HeartbeatOptions();

        options.Interval.Should().Be(TimeSpan.FromSeconds(30));
        options.MetricSuffix.Should().Be("heartbeat");
    }

    [Fact(Timeout = 5000)]
    public async Task OldConstructor_StillBeatsOnTheHeartbeatMetricWithSuccess()
    {
        using var sut = new HeartbeatWorker(_telemetry.Telemetry, 0.01);

        await RunUntilAsync(sut, () => _telemetry.Metrics.Named(MetricName).Count >= 2, TestContext.Current.CancellationToken);

        _telemetry.Metrics.Named(MetricName).Should().AllSatisfy(metric => metric.Tags["success"].Should().Be(true));
        _telemetry.Logs.Should().Contain(log => log.Message.Contains("My heart is still beating"));
    }

    [Fact(Timeout = 5000)]
    public async Task OptionsConstructor_UsesTheMetricSuffix()
    {
        using var sut = new HeartbeatWorker(_telemetry.Telemetry,
                                            new HeartbeatOptions { Interval = TimeSpan.FromMilliseconds(10), MetricSuffix = "alive" });

        await RunUntilAsync(sut, () => _telemetry.Metrics.Named("heartbeat_worker.run_iteration_async.alive").Count >= 1, TestContext.Current.CancellationToken);

        _telemetry.Metrics.Named(MetricName).Should().BeEmpty();
    }

    [Fact(Timeout = 5000)]
    public async Task OptionsConstructor_HonoursTheInterval()
    {
        using var sut = new HeartbeatWorker(_telemetry.Telemetry, new HeartbeatOptions { Interval = TimeSpan.FromHours(1) });

        await RunUntilAsync(sut, () => _telemetry.Metrics.Named(MetricName).Count >= 1, TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);

        _telemetry.Metrics.Named(MetricName).Should().ContainSingle("the next beat is an hour away");
    }

    private static async Task RunUntilAsync(HeartbeatWorker sut, Func<bool> condition, CancellationToken cancellationToken)
    {
        await sut.StartAsync(cancellationToken);
        while (!condition())
        {
            await Task.Delay(5, cancellationToken);
        }

        await sut.StopAsync(cancellationToken);
    }
}
