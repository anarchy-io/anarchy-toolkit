using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Caching.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Caching.Entity;
using Anarchy.Toolkit.Runtime.Workers.Caching.Service;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Workers.Caching.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>Registers snapshot loaders and the worker that refreshes them.</summary>
/// <example>
/// <code language="csharp">
/// services
///     .UseModule(new ModuleRedisCache(c => c.GetRequired&lt;RedisCacheOptions&gt;("Redis")), configuration, environment)
///     .AddSnapshotLoader&lt;CarrierList, CarrierListLoader&gt;(c => new SnapshotLoaderOptions { Interval = TimeSpan.FromMinutes(10) });
/// </code>
/// </example>
public static class SnapshotLoaderServiceCollectionExtensions
{
    /// <param name="services">The service collection.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers <typeparamref name="TLoader"/> as the scoped <see cref="ISnapshotLoader{T}"/> (with <c>TryAdd</c>),
        /// the snapshot cache and freshness health check of <typeparamref name="T"/>
        /// (<c>AddSnapshotFreshnessHealthCheck</c>), and the refresher worker (once).
        /// </summary>
        /// <remarks>Registering the same <typeparamref name="T"/> again keeps the first options and loader.</remarks>
        /// <typeparam name="T">The snapshot's type.</typeparam>
        /// <typeparam name="TLoader">The loader.</typeparam>
        /// <param name="configure">Builds the loader options from the configuration; <see langword="null"/> for the defaults.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddSnapshotLoader<T, TLoader>(Func<IConfiguration, SnapshotLoaderOptions>? configure = null)
            where TLoader : class, ISnapshotLoader<T>
        {
            services.TryAddSingleton(TimeProvider.System);
            services.AddSnapshotFreshnessHealthCheck<T>();
            services.TryAddScoped<ISnapshotLoader<T>, TLoader>();
            services.TryAddSingleton(sp => new SnapshotLoaderRegistration<T>(
                configure?.Invoke(sp.GetRequiredService<IConfiguration>()) ?? new SnapshotLoaderOptions()));
            services.TryAddEnumerable(ServiceDescriptor.Singleton<ISnapshotRefreshJob, SnapshotRefreshJob<T>>(sp => new SnapshotRefreshJob<T>(
                sp.GetRequiredService<IServiceScopeFactory>(),
                sp.GetRequiredService<Infrastructure.Caching.Service.ISnapshotCache<T>>(),
                sp.GetRequiredService<SnapshotLoaderRegistration<T>>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetService<AppTelemetry>() ?? AppTelemetry.Null)));

            return services.AddSnapshotRefresher();
        }

        /// <summary>
        /// Registers the refresher worker once, with the options built by <paramref name="configure"/> (or the
        /// defaults). <c>AddSnapshotLoader</c> calls it; call it first to set the worker's options.
        /// </summary>
        /// <param name="configure">Builds the options from the configuration; <see langword="null"/> for the defaults.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddSnapshotRefresher(Func<IConfiguration, SnapshotRefresherOptions>? configure = null)
        {
            services.TryAddSingleton(TimeProvider.System);
            services.TryAddSingleton(sp => configure?.Invoke(sp.GetRequiredService<IConfiguration>()) ?? new SnapshotRefresherOptions());
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, SnapshotRefresherWorker>(sp => new SnapshotRefresherWorker(
                sp.GetService<AppTelemetry>() ?? AppTelemetry.Null,
                sp.GetServices<ISnapshotRefreshJob>(),
                sp.GetRequiredService<SnapshotRefresherOptions>(),
                sp,
                sp.GetService<IHostApplicationLifetime>())));

            return services;
        }
    }
}
