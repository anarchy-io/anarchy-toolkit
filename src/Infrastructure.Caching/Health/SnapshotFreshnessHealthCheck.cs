using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;
using Anarchy.Toolkit.Infrastructure.Caching.Health.Exceptions;
using Anarchy.Toolkit.Infrastructure.Caching.Service;

namespace Anarchy.Toolkit.Infrastructure.Caching.Health;

/// <summary>
/// Fails while the snapshot of <typeparamref name="T"/> is missing or older than
/// <see cref="SnapshotCacheOptions{T}.MaxAge"/>.
/// </summary>
/// <typeparam name="T">The cached value's type.</typeparam>
/// <param name="cache">The snapshot cache.</param>
/// <param name="options">The options of <typeparamref name="T"/>.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class SnapshotFreshnessHealthCheck<T>(ISnapshotCache<T> cache, SnapshotCacheOptions<T> options,
                                                    TimeProvider timeProvider) : HealthCheckBase
{
    /// <inheritdoc />
    protected override string Name => $"Snapshot freshness: {typeof(T).Name}";

    /// <inheritdoc />
    /// <exception cref="SnapshotMissingException">No snapshot is stored.</exception>
    /// <exception cref="SnapshotStaleException">The snapshot is older than the maximum age.</exception>
    protected override async Task CheckAsync(CancellationToken cancellationToken)
    {
        var snapshot = await cache.GetAsync(cancellationToken) ?? throw new SnapshotMissingException(options.Key);
        var age = timeProvider.GetUtcNow() - snapshot.RefreshedAt;

        if (age > options.MaxAge)
        {
            throw new SnapshotStaleException(options.Key, age, options.MaxAge);
        }
    }
}
