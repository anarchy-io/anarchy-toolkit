using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Anarchy.Toolkit.Testing.Fake.Hosting;
using Anarchy.Toolkit.Testing.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Service.Worker;

public sealed class MonitoredWorkerBaseTest : IDisposable
{
    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public void Constructor_LegacyPublicSignatureIsAvailable() =>
        Assert.NotNull(typeof(MonitoredWorkerBase).GetConstructor([typeof(AppTelemetry), typeof(double), typeof(double), typeof(CorrelationIdOptions)]));

    [Fact]
    public void Constructor_WithServiceProvider_ResolvesRegisteredCorrelationIdOptions()
    {
        var options = new CorrelationIdOptions { CorrelationIdPropertyName = "trace.correlation" };
        using var provider = new ServiceCollection().AddSingleton(options).BuildServiceProvider();

        var sut = new ProviderFixture(_telemetry.Telemetry, provider);

        Assert.Same(options, sut.OptionsRegisteredInProvider);
    }

    [Fact]
    public void Constructor_WithServiceProviderAndNoRegistration_FallsBackToDefaults()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();

        var sut = new ProviderFixture(_telemetry.Telemetry, provider);

        Assert.NotNull(sut.OptionsRegisteredInProvider);
        Assert.Equal(new CorrelationIdOptions().CorrelationIdPropertyName, sut.OptionsRegisteredInProvider.CorrelationIdPropertyName);
    }

    [Fact]
    public void Constructor_WithExplicitCorrelationIdOptions_PrefersExplicitOptions()
    {
        var registered = new CorrelationIdOptions { CorrelationIdPropertyName = "registered" };
        var explicitOptions = new CorrelationIdOptions { CorrelationIdPropertyName = "explicit" };
        using var provider = new ServiceCollection().AddSingleton(registered).BuildServiceProvider();

        var sut = new ProviderFixture(_telemetry.Telemetry, provider, explicitOptions);

        Assert.Same(explicitOptions, sut.OptionsRegisteredInProvider);
    }

    [Theory]
    [InlineData(WorkerFailurePolicy.Swallow)]
    [InlineData(WorkerFailurePolicy.StopHost)]
    [InlineData(WorkerFailurePolicy.Rethrow)]
    public async Task ExecuteAsync_WhenWorkFails_AppliesTheSelectedPolicy(WorkerFailurePolicy policy)
    {
        using var lifetime = new TestHostApplicationLifetime();
        var failure = new InvalidOperationException("failed");
        var sut = new Fixture(_telemetry.Telemetry, policy, lifetime, _ => Task.FromException<bool>(failure));

        if (policy == WorkerFailurePolicy.Rethrow)
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => sut.RunAsync(TestContext.Current.CancellationToken)));
        }
        else
        {
            await sut.RunAsync(TestContext.Current.CancellationToken);
        }

        Assert.True(sut.Finished);
        Assert.Equal(policy == WorkerFailurePolicy.StopHost ? 1 : 0, lifetime.StopApplicationCallCount);
        Assert.Contains(_telemetry.Logs, log => log.Exception == failure && log.Message.Contains("Worker failed"));
    }

    [Fact]
    public async Task ExecuteAsync_WhenHostStops_DoesNotApplyFailurePolicy()
    {
        using var lifetime = new TestHostApplicationLifetime();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var sut = new Fixture(_telemetry.Telemetry, WorkerFailurePolicy.StopHost, lifetime, async token => {
            await cts.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return false;
        });

        await sut.RunAsync(cts.Token);

        Assert.True(sut.Finished);
        Assert.Equal(0, lifetime.StopApplicationCallCount);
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

    private sealed class ProviderFixture(AppTelemetry telemetry, IServiceProvider serviceProvider,
        CorrelationIdOptions? correlationIdOptions = null)
        : MonitoredWorkerBase(telemetry, serviceProvider,
            correlationIdOptions: correlationIdOptions)
    {
        public CorrelationIdOptions OptionsRegisteredInProvider => CorrelationIdOptions;

        protected override Task<bool> RunIterationAsync(CancellationToken stoppingToken) =>
            Task.FromResult(false);
    }
}
