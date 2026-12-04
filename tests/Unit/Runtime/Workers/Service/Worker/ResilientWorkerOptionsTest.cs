using Anarchy.Toolkit.Core.Exceptions;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Anarchy.Toolkit.Testing.Telemetry;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Service.Worker;

public sealed class ResilientWorkerOptionsTest : IDisposable
{
    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public void Constructor_LegacyPublicSignatureIsAvailable() =>
        Assert.NotNull(typeof(ResilientWorkerBase).GetConstructor([typeof(AppTelemetry), typeof(double), typeof(double), typeof(double), typeof(CorrelationIdOptions)]));

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenLegacyAttemptTimesOut_Retries()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var sut = new LegacyFixture(_telemetry.Telemetry, cts);

        await sut.RunAsync(cts.Token);

        Assert.Equal(2, sut.Calls);
        Assert.Contains(_telemetry.Logs, log => log.Exception is OperationTimeoutException && log.Message.Contains("Worker action failed; retrying"));
    }

    [Fact]
    public void Constructor_WhenOptionsAreInvalid_RejectsConfiguration()
    {
        Assert.Throws<OutOfRangeArgumentException>(() => new Fixture(_telemetry.Telemetry,
            new ResilientWorkerOptions { MaxRetryAttempts = -1 }, null, _ => Task.FromResult(false)));
        Assert.Throws<OutOfRangeArgumentException>(() => new Fixture(_telemetry.Telemetry,
            new ResilientWorkerOptions { MaxRetryDelay = TimeSpan.FromSeconds(-1) }, null, _ => Task.FromResult(false)));
        Assert.Throws<OutOfRangeArgumentException>(() => new Fixture(_telemetry.Telemetry,
            new ResilientWorkerOptions { AttemptTimeout = TimeSpan.Zero }, null, _ => Task.FromResult(false)));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenRetryDelayExceedsMaximum_CapsDelay()
    {
        var maximumDelay = TimeSpan.FromMilliseconds(20);
        var sut = new Fixture(_telemetry.Telemetry, new ResilientWorkerOptions
        {
            MaxRetryAttempts = 1,
            MaxRetryDelay = maximumDelay
        }, null, _ => Task.FromException<bool>(new InvalidOperationException("failure")), 1);

        await sut.RunAsync(TestContext.Current.CancellationToken);

        var log = Assert.Single(_telemetry.Logs, log => log.Message.Contains("Worker action failed; retrying"));
        Assert.Equal(maximumDelay, log.Property("@RetryDelay"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ExecuteAsync_WhenRetriesAreExhausted_AppliesFailurePolicy(int retries)
    {
        var lifetime = new Mock<IHostApplicationLifetime>();
        var sut = new Fixture(_telemetry.Telemetry, new ResilientWorkerOptions
        {
            MaxRetryAttempts = retries,
            MaxRetryDelay = TimeSpan.Zero,
            FailurePolicy = WorkerFailurePolicy.StopHost
        }, lifetime.Object, _ => Task.FromException<bool>(new InvalidOperationException("failure")));

        await sut.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(retries + 1, sut.Calls);
        Assert.True(sut.Finished);
        lifetime.Verify(x => x.StopApplication(), Times.Once());
        Assert.Equal(retries, _telemetry.Logs.Count(log => log.Message.Contains("Worker action failed; retrying")));
        Assert.All(_telemetry.Logs.Where(log => log.Message.Contains("Worker action failed; retrying")),
            log => Assert.Equal(TimeSpan.Zero, log.Property("@RetryDelay")));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenAttemptTimesOut_RetriesAndReportsTimeout()
    {
        var sut = new Fixture(_telemetry.Telemetry, new ResilientWorkerOptions
        {
            MaxRetryAttempts = 1,
            MaxRetryDelay = TimeSpan.Zero,
            AttemptTimeout = TimeSpan.FromMilliseconds(20),
            FailurePolicy = WorkerFailurePolicy.Rethrow
        }, null, async token => {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return false;
        });

        var exception = await Assert.ThrowsAsync<OperationTimeoutException>(() => sut.RunAsync(TestContext.Current.CancellationToken));

        Assert.IsAssignableFrom<OperationCanceledException>(exception.InnerException);
        Assert.Equal(2, sut.Calls);
        Assert.True(sut.Finished);
        Assert.Contains(_telemetry.Logs, log => log.Exception is OperationTimeoutException && log.Message.Contains("Worker action failed; retrying"));
        Assert.Contains(_telemetry.Logs, log => log.Exception is OperationTimeoutException && log.Message.Contains("Worker failed"));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenHostStopsDuringAttempt_DoesNotRetryOrStopHost()
    {
        var lifetime = new Mock<IHostApplicationLifetime>();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var sut = new Fixture(_telemetry.Telemetry, new ResilientWorkerOptions
        {
            AttemptTimeout = TimeSpan.FromSeconds(1),
            FailurePolicy = WorkerFailurePolicy.StopHost
        }, lifetime.Object, async token => {
            await cts.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return false;
        });

        await sut.RunAsync(cts.Token);

        Assert.Equal(1, sut.Calls);
        lifetime.Verify(x => x.StopApplication(), Times.Never());
        Assert.DoesNotContain(_telemetry.Logs, log => log.Message.Contains("Worker action failed; retrying"));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenTimeoutAndHostStopBothCancel_HostShutdownTakesPrecedence()
    {
        var lifetime = new Mock<IHostApplicationLifetime>();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var sut = new Fixture(_telemetry.Telemetry, new ResilientWorkerOptions
        {
            AttemptTimeout = TimeSpan.FromMilliseconds(20),
            FailurePolicy = WorkerFailurePolicy.StopHost
        }, lifetime.Object, async token => {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException)
            {
                await cts.CancelAsync();
                throw;
            }
            return false;
        });

        await sut.RunAsync(cts.Token);

        Assert.Equal(1, sut.Calls);
        lifetime.Verify(x => x.StopApplication(), Times.Never());
        Assert.DoesNotContain(_telemetry.Logs, log => log.Message.Contains("Worker action failed; retrying") || log.Message.Contains("Worker failed"));
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenHostStopsDuringRetryDelay_DoesNotRetryOrStopHost()
    {
        var lifetime = new Mock<IHostApplicationLifetime>();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var sut = new Fixture(_telemetry.Telemetry, new ResilientWorkerOptions
        {
            FailurePolicy = WorkerFailurePolicy.StopHost
        }, lifetime.Object, _ => Task.FromException<bool>(new InvalidOperationException("failure")), 10);
        var run = sut.RunAsync(cts.Token);
        while (!_telemetry.Logs.Any(log => log.Message.Contains("Worker action failed; retrying")))
        {
            await Task.Delay(2, TestContext.Current.CancellationToken);
        }

        await cts.CancelAsync();
        await run;

        Assert.Equal(1, sut.Calls);
        lifetime.Verify(x => x.StopApplication(), Times.Never());
    }

    [Fact(Timeout = 5000)]
    public async Task ExecuteAsync_WhenAttemptTimeoutIsNotConfigured_WaitsForHostCancellation()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sut = new Fixture(_telemetry.Telemetry, new ResilientWorkerOptions(), null, async token => {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return false;
        });
        var run = sut.RunAsync(cts.Token);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(run.IsCompleted);
        await cts.CancelAsync();
        await run;
        Assert.Equal(1, sut.Calls);
    }

    private sealed class Fixture(AppTelemetry telemetry, ResilientWorkerOptions options, IHostApplicationLifetime? lifetime,
        Func<CancellationToken, Task<bool>> work, double interval = 0.01)
        : ResilientWorkerBase(telemetry, options, lifetime, interval, interval)
    {
        private int _calls;
        public int Calls => _calls;
        public Task RunAsync(CancellationToken token) => ExecuteAsync(token);
        protected override Task<bool> PerformWorkAsync(CancellationToken token)
        {
            Interlocked.Increment(ref _calls);
            return work(token);
        }
    }

    private sealed class LegacyFixture(AppTelemetry telemetry, CancellationTokenSource stopping)
        : ResilientWorkerBase(telemetry, 0.01, 0.01, 0.02)
    {
        public int Calls { get; private set; }
        public Task RunAsync(CancellationToken token) => ExecuteAsync(token);

        protected override async Task<bool> PerformWorkAsync(CancellationToken token)
        {
            if (++Calls == 2)
            {
                await stopping.CancelAsync();
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return false;
        }
    }
}
