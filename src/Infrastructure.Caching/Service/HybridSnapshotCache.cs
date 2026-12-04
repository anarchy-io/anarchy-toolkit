using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;
using Microsoft.Extensions.Caching.Hybrid;

namespace Anarchy.Toolkit.Infrastructure.Caching.Service;

/// <summary>
/// <see cref="ISnapshotCache{T}"/> over <see cref="HybridCache"/>.
/// </summary>
/// <typeparam name="T">The cached value's type.</typeparam>
/// <param name="cache">The hybrid cache.</param>
/// <param name="options">The options of <typeparamref name="T"/>.</param>
/// <param name="timeProvider">The clock stamping <see cref="CacheSnapshot{T}.RefreshedAt"/>.</param>
/// <param name="telemetry">Counts hits, misses and writes.</param>
public sealed class HybridSnapshotCache<T>(HybridCache cache, SnapshotCacheOptions<T> options,
                                           TimeProvider timeProvider, AppTelemetry telemetry) : ISnapshotCache<T>
{
    // A miss must neither run a factory nor write the shared layer. Local writes stay enabled so that a shared-layer
    // hit is kept in memory for the type's LocalCacheExpiration; a miss stores nothing because no value is produced.
    private readonly HybridCacheEntryOptions _readOnly = new()
    {
        Expiration = options.Expiration,
        LocalCacheExpiration = options.LocalCacheExpiration,
        Flags = HybridCacheEntryFlags.DisableUnderlyingData | HybridCacheEntryFlags.DisableDistributedCacheWrite
    };

    private static readonly CallSite GetCallSite = new(nameof(HybridSnapshotCache<T>), nameof(GetAsync));
    private static readonly CallSite SetCallSite = new(nameof(HybridSnapshotCache<T>), nameof(SetAsync));
    private static readonly KeyValuePair<string, object?>[] Tags = [new("type", typeof(T).Name)];

    /// <inheritdoc />
    public async ValueTask<CacheSnapshot<T>?> GetAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await cache.GetOrCreateAsync<CacheSnapshot<T>?>(
            options.Key, static _ => ValueTask.FromResult<CacheSnapshot<T>?>(null), _readOnly,
            cancellationToken: cancellationToken);

        telemetry.IncrementCounter(GetCallSite, snapshot is null ? "miss" : "hit", 1, Tags);
        return snapshot;
    }

    /// <inheritdoc />
    public async ValueTask<CacheSnapshot<T>> SetAsync(T value, CancellationToken cancellationToken = default)
    {
        var snapshot = new CacheSnapshot<T>(value, timeProvider.GetUtcNow());
        await cache.SetAsync(options.Key, snapshot, new HybridCacheEntryOptions
        {
            Expiration = options.Expiration,
            LocalCacheExpiration = options.LocalCacheExpiration
        }, cancellationToken: cancellationToken);

        telemetry.IncrementCounter(SetCallSite, "write", 1, Tags);
        return snapshot;
    }
}
