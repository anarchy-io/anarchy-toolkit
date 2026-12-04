using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;
using Anarchy.Toolkit.Infrastructure.Caching.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Caching.Health;
using Anarchy.Toolkit.Infrastructure.Caching.Service;
using AwesomeAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Caching;

public class SnapshotCacheTest
{
    private const string Key = "snapshot:test";

    public sealed record Carriers(string[] Names);

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static readonly SnapshotCacheOptions<Carriers> SnapshotOptions = new()
    {
        Key = Key,
        LocalCacheExpiration = TimeSpan.FromSeconds(30),
        MaxAge = TimeSpan.FromMinutes(5)
    };

    // HybridCache ignores an IDistributedCache whose exact type is MemoryDistributedCache (it treats it as redundant
    // with its memory layer), so the shared layer is wrapped to behave like a real out-of-process store.
    private sealed class SharedCache : IDistributedCache
    {
        private readonly MemoryDistributedCache _inner = new(Options.Create(new MemoryDistributedCacheOptions()));

        public byte[]? Get(string key) => _inner.Get(key);

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => _inner.GetAsync(key, token);

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => _inner.Set(key, value, options);

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options,
                             CancellationToken token = default) => _inner.SetAsync(key, value, options, token);

        public void Refresh(string key) => _inner.Refresh(key);

        public Task RefreshAsync(string key, CancellationToken token = default) => _inner.RefreshAsync(key, token);

        public void Remove(string key) => _inner.Remove(key);

        public Task RemoveAsync(string key, CancellationToken token = default) => _inner.RemoveAsync(key, token);
    }

#pragma warning disable CS0618 // MemoryCacheOptions.Clock only accepts the obsolete ISystemClock.
    private sealed class ManualClock(DateTimeOffset now) : Microsoft.Extensions.Internal.ISystemClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private static MemoryCache NewLocalCache(ManualClock clock) => new(new MemoryCacheOptions { Clock = clock });
#pragma warning restore CS0618

    private static SharedCache NewDistributedCache() => new();

    private static ServiceProvider NewProvider(IDistributedCache shared, IMemoryCache? local = null,
                                               TimeProvider? clock = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(shared);
        if (local is not null)
        {
            services.AddSingleton(local);
        }

        if (clock is not null)
        {
            services.AddSingleton(clock);
        }

        return services.AddSnapshotCache(SnapshotOptions).BuildServiceProvider();
    }

    [Fact]
    public async Task GetAsync_OnAMiss_ReturnsNullAndStoresNothing()
    {
        var shared = NewDistributedCache();
        using var local = NewLocalCache(new ManualClock(DateTimeOffset.UtcNow));
        await using var provider = NewProvider(shared, local);
        var cache = provider.GetRequiredService<ISnapshotCache<Carriers>>();

        var first = await cache.GetAsync(TestContext.Current.CancellationToken);
        var second = await cache.GetAsync(TestContext.Current.CancellationToken);

        first.Should().BeNull();
        second.Should().BeNull();
        (await shared.GetAsync(Key, TestContext.Current.CancellationToken)).Should().BeNull();
        local.Count.Should().Be(0);
    }

    [Fact]
    public async Task SetAsync_ThenGetAsync_ReturnsTheSnapshot()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
        await using var provider = NewProvider(NewDistributedCache(), clock: clock);
        var cache = provider.GetRequiredService<ISnapshotCache<Carriers>>();

        var stored = await cache.SetAsync(new Carriers(["DHL", "PostNL"]), TestContext.Current.CancellationToken);
        var read = await cache.GetAsync(TestContext.Current.CancellationToken);

        stored.RefreshedAt.Should().Be(clock.Now);
        read.Should().NotBeNull();
        read.RefreshedAt.Should().Be(clock.Now);
        read.Value.Names.Should().Equal("DHL", "PostNL");
    }

    [Fact]
    public async Task GetAsync_InAnotherProcess_ReadsTheSharedLayerAgainAfterTheLocalExpiration()
    {
        var shared = NewDistributedCache();
        var readerClock = new ManualClock(DateTimeOffset.UtcNow);
        using var readerLocal = NewLocalCache(readerClock);
        await using var writerProvider = NewProvider(shared);
        await using var readerProvider = NewProvider(shared, readerLocal);
        var writer = writerProvider.GetRequiredService<ISnapshotCache<Carriers>>();
        var reader = readerProvider.GetRequiredService<ISnapshotCache<Carriers>>();

        await writer.SetAsync(new Carriers(["DHL"]), TestContext.Current.CancellationToken);
        var first = await reader.GetAsync(TestContext.Current.CancellationToken);

        await writer.SetAsync(new Carriers(["PostNL"]), TestContext.Current.CancellationToken);
        var cached = await reader.GetAsync(TestContext.Current.CancellationToken);

        readerClock.UtcNow += SnapshotOptions.LocalCacheExpiration + TimeSpan.FromSeconds(1);
        var refreshed = await reader.GetAsync(TestContext.Current.CancellationToken);

        first.Should().NotBeNull("the reader sees what the writer stored in the shared layer");
        first.Value.Names.Should().Equal("DHL");
        cached!.Value.Names.Should().Equal(["DHL"], "the reader still holds its local copy");
        refreshed!.Value.Names.Should().Equal(["PostNL"], "the local copy expired, so the shared layer is read again");
    }

    [Fact]
    public async Task FreshnessCheck_FailsWhileTheSnapshotIsMissing()
    {
        await using var provider = NewProvider(NewDistributedCache());
        var check = provider.GetRequiredService<SnapshotFreshnessHealthCheck<Carriers>>();

        var outcome = await check.RunAsync(TestContext.Current.CancellationToken);

        outcome.Result.Should().Be(HealthCheckResult.Failed.ToDescription());
    }

    [Fact]
    public async Task FreshnessCheck_PassesWithinTheMaximumAgeAndFailsPastIt()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
        await using var provider = NewProvider(NewDistributedCache(), clock: clock);
        var check = provider.GetRequiredService<SnapshotFreshnessHealthCheck<Carriers>>();
        await provider.GetRequiredService<ISnapshotCache<Carriers>>()
                      .SetAsync(new Carriers(["DHL"]), TestContext.Current.CancellationToken);

        clock.Now += TimeSpan.FromMinutes(4);
        var fresh = await check.RunAsync(TestContext.Current.CancellationToken);
        clock.Now += TimeSpan.FromMinutes(2);
        var stale = await check.RunAsync(TestContext.Current.CancellationToken);

        fresh.Result.Should().Be(HealthCheckResult.Passed.ToDescription());
        stale.Result.Should().Be(HealthCheckResult.Failed.ToDescription());
    }

    [Fact]
    public void AddSnapshotCache_KeepsExistingRegistrations()
    {
        var custom = new SnapshotCacheOptions<Carriers> { Key = "custom" };
        var services = new ServiceCollection();
        services.AddSingleton(custom);

        services.AddSnapshotCache(SnapshotOptions);
        services.AddSnapshotCache<Carriers>();

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<SnapshotCacheOptions<Carriers>>().Should().BeSameAs(custom);
        services.Count(d => d.ServiceType == typeof(ISnapshotCache<Carriers>)).Should().Be(1);
    }

    [Fact]
    public async Task AddSnapshotFreshnessHealthCheck_AddsTheCheckToTheReportsOnce()
    {
        var services = new ServiceCollection();
        services.AddSnapshotCache<Carriers>();

        services.Count(d => d.ServiceType == typeof(IHealthCheck)).Should().Be(0, "the check is opt-in");

        services.AddSnapshotFreshnessHealthCheck<Carriers>().AddSnapshotFreshnessHealthCheck<Carriers>();

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetServices<IHealthCheck>().Should().ContainSingle()
            .Which.Should().BeOfType<SnapshotFreshnessHealthCheck<Carriers>>();
        provider.GetService<SnapshotFreshnessHealthCheck<Carriers>>().Should().NotBeNull("the concrete registration is kept");
    }
}
