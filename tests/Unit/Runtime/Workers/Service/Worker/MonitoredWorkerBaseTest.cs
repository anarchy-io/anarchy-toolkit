using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Anarchy.Toolkit.Testing.Telemetry;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Service.Worker;

public sealed class MonitoredWorkerBaseTest : IDisposable
{
    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public void Constructor_LegacyPublicSignatureIsAvailable() =>
        Assert.NotNull(typeof(MonitoredWorkerBase).GetConstructor([typeof(AppTelemetry), typeof(double), typeof(double), typeof(CorrelationIdOptions)]));

    [Theory]
    [InlineData(WorkerFailurePolicy.Swallow)]
    [InlineData(WorkerFailurePolicy.StopHost)]
    [InlineData(WorkerFailurePolicy.Rethrow)]
    public async Task ExecuteAsync_WhenWorkFails_AppliesTheSelectedPolicy(WorkerFailurePolicy policy)
    {
        var lifetime = new Mock<IHostApplicationLifetime>();
        var failure = new InvalidOperationException("failed");
        var sut = new Fixture(_telemetry.Telemetry, policy, lifetime.Object, _ => Task.FromException<bool>(failure));

        if (policy == WorkerFailurePolicy.Rethrow)
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => sut.RunAsync(TestContext.Current.CancellationToken)));
        else
            await sut.RunAsync(TestContext.Current.CancellationToken);

        Assert.True(sut.Finished);
        lifetime.Verify(x => x.StopApplication(), policy == WorkerFailurePolicy.StopHost ? Times.Once() : Times.Never());
        Assert.Contains(_telemetry.Logs, log => log.Exception == failure && log.Message.Contains("Worker failed"));
    }

    [Fact]
    public async Task ExecuteAsync_WhenHostStops_DoesNotApplyFailurePolicy()
    {
        var lifetime = new Mock<IHostApplicationLifetime>();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var sut = new Fixture(_telemetry.Telemetry, WorkerFailurePolicy.StopHost, lifetime.Object, async token => {
            cts.Cancel();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return false;
        });

        await sut.RunAsync(cts.Token);

        Assert.True(sut.Finished);
        lifetime.Verify(x => x.StopApplication(), Times.Never());
        Assert.DoesNotContain(_telemetry.Logs, log => log.Message.Contains("Worker failed"));
    }

    [Fact]
    public void Constructor_WhenStopHostHasNoLifetime_RejectsConfiguration() =>
        Assert.Throws<ArgumentNullException>(() => new Fixture(_telemetry.Telemetry, WorkerFailurePolicy.StopHost, null, _ => Task.FromResult(false)));

    private sealed class Fixture(AppTelemetry telemetry, WorkerFailurePolicy policy, IHostApplicationLifetime? lifetime,
        Func<CancellationToken, Task<bool>> work) : MonitoredWorkerBase(telemetry, policy, lifetime)
    {
        public Task RunAsync(CancellationToken token) => ExecuteAsync(token);

        protected override Task<bool> RunIterationAsync(CancellationToken stoppingToken) => work(stoppingToken);
    }
}
