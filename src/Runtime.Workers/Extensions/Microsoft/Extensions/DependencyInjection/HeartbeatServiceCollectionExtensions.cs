using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the heartbeat: <see cref="HeartbeatOptions"/> and the <see cref="HeartbeatWorker"/> hosted service.
/// </summary>
/// <remarks>
/// Registering it more than once keeps the first registration: there is a single <see cref="HeartbeatWorker"/> and a
/// single <see cref="HeartbeatOptions"/>. Lambda jobs (<c>LambdaJobEntryPointBase</c> in
/// <c>Anarchy.Toolkit.Runtime.Aws</c>) do not start the hosted service; they find the heartbeat through the keyed
/// <see cref="string"/> <see cref="HeartbeatMetricSuffixKey"/> and beat once per invocation instead.
/// </remarks>
/// <example>
/// <code language="csharp">
/// services.AddHeartbeat();
/// services.AddHeartbeat(configuration => new HeartbeatOptions { Interval = TimeSpan.FromSeconds(60) });
/// </code>
/// </example>
public static class HeartbeatServiceCollectionExtensions
{
    /// <summary>
    /// The service key of the heartbeat's metric suffix (a keyed <see cref="string"/>), which tells hosts without
    /// hosted services that the heartbeat is enabled.
    /// </summary>
    public const string HeartbeatMetricSuffixKey = global::Anarchy.Toolkit.Core.Telemetry.MetricSuffixes.HeartbeatServiceKey;

    /// <param name="services">The service collection.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the heartbeat once, with the options built by <paramref name="configure"/> (or the defaults).
        /// </summary>
        /// <param name="configure">Builds the options from the configuration; <see langword="null"/> for the defaults.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddHeartbeat(Func<IConfiguration, HeartbeatOptions>? configure = null)
        {
            services.TryAddSingleton(sp => configure?.Invoke(sp.GetRequiredService<IConfiguration>()) ?? new HeartbeatOptions());
            services.TryAddKeyedSingleton(HeartbeatMetricSuffixKey,
                                          (sp, _) => sp.GetRequiredService<HeartbeatOptions>().MetricSuffix);
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, HeartbeatWorker>(
                sp => new HeartbeatWorker(sp.GetRequiredService<AppTelemetry>(), sp.GetRequiredService<HeartbeatOptions>())));

            return services;
        }
    }
}
