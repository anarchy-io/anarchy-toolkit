using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;
using Anarchy.Toolkit.Infrastructure.Caching.Health;
using Anarchy.Toolkit.Infrastructure.Caching.Service;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Infrastructure.Caching.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers typed snapshot caches.
/// </summary>
public static class SnapshotCacheExtensions
{
    /// <summary>
    /// Registers <see cref="ISnapshotCache{T}"/>, its options and <see cref="SnapshotFreshnessHealthCheck{T}"/>,
    /// adding <see cref="HybridCache"/> when none is registered. Existing registrations are kept.
    /// </summary>
    /// <remarks>
    /// The shared layer is whichever <c>IDistributedCache</c> is registered (for example through
    /// <c>ModuleRedisCache</c> or <c>ModuleDynamoDbCache</c>); without one, the cache is local to the process.
    /// </remarks>
    /// <typeparam name="T">The cached value's type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="options">The options of <typeparamref name="T"/>; defaults when <see langword="null"/>.</param>
    /// <returns><paramref name="services"/>, for chaining.</returns>
    public static IServiceCollection AddSnapshotCache<T>(this IServiceCollection services,
                                                         SnapshotCacheOptions<T>? options = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHybridCache();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(options ?? new SnapshotCacheOptions<T>());
        services.TryAddSingleton<ISnapshotCache<T>>(provider => new HybridSnapshotCache<T>(
            provider.GetRequiredService<HybridCache>(),
            provider.GetRequiredService<SnapshotCacheOptions<T>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<AppTelemetry>() ?? AppTelemetry.Null));
        services.TryAddSingleton<SnapshotFreshnessHealthCheck<T>>();

        return services;
    }
}
