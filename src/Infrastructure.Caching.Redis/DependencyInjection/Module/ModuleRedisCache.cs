using Anarchy.Toolkit.Core.Composition.Module;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Infrastructure.Caching.Redis.DependencyInjection.Module;

/// <summary>
/// Registers Redis as the <c>IDistributedCache</c>, the shared layer of the snapshot caches.
/// </summary>
/// <param name="options">Builds the Redis cache options from the application's configuration.</param>
/// <example>
/// <code language="csharp">
/// var module = new ModuleRedisCache(cfg =&gt; new RedisCacheOptions
/// {
///     Configuration = cfg["Cache:Redis"],
///     InstanceName = "carriers:"
/// });
/// </code>
/// </example>
public sealed class ModuleRedisCache(Func<IConfiguration, RedisCacheOptions> options) : IDependencyInjectionModule
{
    private readonly Func<IConfiguration, RedisCacheOptions> _options =
        options ?? throw new ArgumentNullException(nameof(options));

    /// <inheritdoc />
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment)
    {
        var configured = _options(configuration) ?? throw new InvalidOperationException(
            $"The {nameof(ModuleRedisCache)} options factory returned no options.");

        return services.AddStackExchangeRedisCache(target => {
            target.Configuration = configured.Configuration;
            target.ConfigurationOptions = configured.ConfigurationOptions;
            target.ConnectionMultiplexerFactory = configured.ConnectionMultiplexerFactory;
            target.InstanceName = configured.InstanceName;
            target.ProfilingSession = configured.ProfilingSession;
        });
    }
}
