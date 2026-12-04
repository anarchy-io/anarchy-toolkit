using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Infrastructure.Caching.Health;
using Anarchy.Toolkit.Infrastructure.Caching.Service;
using Anarchy.Toolkit.Runtime.Workers.Caching.Entity;
using Anarchy.Toolkit.Runtime.Workers.Caching.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Caching.Service;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Caching.Service;

public sealed class SnapshotRefresherWorkerTest : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly TestTelemetry _telemetry = new();

    public void Dispose() => _telemetry.Dispose();

    [Fact]
    public async Task Load_Failure_KeepsTheLastGoodSnapshot()
    {
        var loader = new ScriptedLoader<Carriers>(_ => Task.FromResult(new Carriers(["ups"])));
        await using var provider = Build(services => services.AddSingleton(loader)
            .AddSnapshotLoader<Carriers, ScriptedLoaderAdapter<Carriers>>(_ => new SnapshotLoaderOptions { Interval = TimeSpan.Zero }));
        var job = provider.GetServices<ISnapshotRefreshJob>().Single();

        await job.RunIfDueAsync(Ct);
        loader.Next = _ => throw new InvalidOperationException("source down");
        await job.RunIfDueAsync(Ct);

        var snapshot = await provider.GetRequiredService<ISnapshotCache<Carriers>>().GetAsync(Ct);
        snapshot!.Value.Names.Should().Equal("ups");
        _telemetry.Metrics.Named("snapshot_refresher.load.execution_count")
            .Select(metric => metric.Tags["outcome"]).Should().Equal("success", "failure");
    }

    [Fact]
    public async Task Load_Timeout_IsAbandonedEvenWhenTheLoaderIgnoresItsToken()
    {
        var loader = new ScriptedLoader<Carriers>(_ => new TaskCompletionSource<Carriers>().Task);
        await using var provider = Build(services => services.AddSingleton(loader)
            .AddSnapshotLoader<Carriers, ScriptedLoaderAdapter<Carriers>>(_ => new SnapshotLoaderOptions
            {
                Timeout = TimeSpan.FromMilliseconds(100)
            }));

        var ran = await provider.GetServices<ISnapshotRefreshJob>().Single().RunIfDueAsync(Ct).WaitAsync(TimeSpan.FromSeconds(5), Ct);

        ran.Should().BeTrue();
        (await provider.GetRequiredService<ISnapshotCache<Carriers>>().GetAsync(Ct)).Should().BeNull();
        _telemetry.Metrics.Named("snapshot_refresher.load.execution_count").Single().Tags["outcome"].Should().Be("timeout");
    }

    [Fact]
    public async Task Load_IsNotRepeatedBeforeItsInterval()
    {
        var calls = 0;
        var loader = new ScriptedLoader<Carriers>(_ => Task.FromResult(new Carriers([$"call {++calls}"])));
        await using var provider = Build(services => services.AddSingleton(loader)
            .AddSnapshotLoader<Carriers, ScriptedLoaderAdapter<Carriers>>(_ => new SnapshotLoaderOptions { Interval = TimeSpan.FromHours(1) }));
        var job = provider.GetServices<ISnapshotRefreshJob>().Single();

        (await job.RunIfDueAsync(Ct)).Should().BeTrue();
        (await job.RunIfDueAsync(Ct)).Should().BeFalse();
        calls.Should().Be(1);
    }

    [Fact]
    public async Task StartAsync_PreloadsBeforeReportingStarted_SoTheFreshnessCheckPasses()
    {
        var loader = new ScriptedLoader<Carriers>(async _ => {
            await Task.Delay(50, Ct);
            return new Carriers(["dhl"]);
        });
        await using var provider = Build(services => services.AddSingleton(loader)
            .AddSnapshotLoader<Carriers, ScriptedLoaderAdapter<Carriers>>());

        (await RunFreshnessCheckAsync(provider)).Problem.Should().NotBeNull("nothing is loaded before the worker starts");

        var worker = provider.GetServices<IHostedService>().OfType<SnapshotRefresherWorker>().Single();
        await worker.StartAsync(Ct);
        try
        {
            (await RunFreshnessCheckAsync(provider)).Problem.Should().BeNull();
        }
        finally
        {
            await worker.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task Worker_LoadsEverySnapshotInParallel()
    {
        // Each loader waits until both have started: run one after the other, they would time out.
        var started = 0;
        var bothStarted = new TaskCompletionSource();
        async Task<T> LoadTogether<T>(T value)
        {
            if (Interlocked.Increment(ref started) == 2)
            {
                bothStarted.SetResult();
            }

            await bothStarted.Task;
            return value;
        }

        await using var provider = Build(services => services
            .AddSingleton(new ScriptedLoader<Carriers>(_ => LoadTogether(new Carriers(["ups"]))))
            .AddSingleton(new ScriptedLoader<Depots>(_ => LoadTogether(new Depots(3))))
            .AddSnapshotLoader<Carriers, ScriptedLoaderAdapter<Carriers>>(_ => new SnapshotLoaderOptions { Timeout = TimeSpan.FromSeconds(2) })
            .AddSnapshotLoader<Depots, ScriptedLoaderAdapter<Depots>>(_ => new SnapshotLoaderOptions { Timeout = TimeSpan.FromSeconds(2) }));

        var worker = provider.GetServices<IHostedService>().OfType<SnapshotRefresherWorker>().Single();
        await worker.StartAsync(Ct);
        await worker.StopAsync(Ct);

        (await provider.GetRequiredService<ISnapshotCache<Carriers>>().GetAsync(Ct)).Should().NotBeNull();
        (await provider.GetRequiredService<ISnapshotCache<Depots>>().GetAsync(Ct)).Should().NotBeNull();
    }

    [Fact]
    public async Task AddSnapshotLoader_RegistersOneWorkerOneJobPerTypeAndTheFreshnessChecks()
    {
        await using var provider = Build(services => services
            .AddSingleton(new ScriptedLoader<Carriers>(_ => Task.FromResult(new Carriers([]))))
            .AddSingleton(new ScriptedLoader<Depots>(_ => Task.FromResult(new Depots(0))))
            .AddSnapshotLoader<Carriers, ScriptedLoaderAdapter<Carriers>>()
            .AddSnapshotLoader<Carriers, ScriptedLoaderAdapter<Carriers>>()
            .AddSnapshotLoader<Depots, ScriptedLoaderAdapter<Depots>>());
        await using var scope = provider.CreateAsyncScope();

        provider.GetServices<IHostedService>().OfType<SnapshotRefresherWorker>().Should().ContainSingle();
        provider.GetServices<ISnapshotRefreshJob>().Select(job => job.Name).Should().Equal(nameof(Carriers), nameof(Depots));
        scope.ServiceProvider.GetServices<IHealthCheck>().Should().HaveCount(2)
            .And.ContainItemsAssignableTo<HealthCheckBase>();
    }

    private ServiceProvider Build(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton(_telemetry.Telemetry);
        configure(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static async Task<HealthCheckOutcome> RunFreshnessCheckAsync(IServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var check = scope.ServiceProvider.GetServices<IHealthCheck>().OfType<SnapshotFreshnessHealthCheck<Carriers>>().Single();
        return await check.RunAsync(Ct);
    }

    public sealed record Carriers(string[] Names);

    public sealed record Depots(int Count);

    public sealed class ScriptedLoader<T>(Func<CancellationToken?, Task<T>> next)
    {
        public Func<CancellationToken?, Task<T>> Next { get; set; } = next;
    }

    public sealed class ScriptedLoaderAdapter<T>(ScriptedLoader<T> script) : ISnapshotLoader<T>
    {
        public Task<T> LoadAsync(CancellationToken? cancellationToken = null) => script.Next(cancellationToken);
    }
}
