using Anarchy.Toolkit.Core.Telemetry.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Telemetry.StatsD.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StatsdClient;

namespace Anarchy.Toolkit.Infrastructure.Telemetry.StatsD.DependencyInjection.Module;

/// <summary>Registers DogStatsD metrics using configuration supplied by the composition root.</summary>
public sealed class ModuleStatsDTelemetry : ModuleTelemetryBase
{
    private readonly Func<IConfiguration, StatsdConfig> _config;
    private readonly StatsDTelemetryOptions _options;

    /// <summary>Uses the supplied client configuration and records durations in seconds.</summary>
    public ModuleStatsDTelemetry(Func<IConfiguration, StatsdConfig> config, bool useDistributions = false)
        : this(config, new StatsDTelemetryOptions { UseDistributions = useDistributions })
    {
    }

    /// <summary>Uses the supplied client configuration and metric mapping options.</summary>
    public ModuleStatsDTelemetry(Func<IConfiguration, StatsdConfig> config, StatsDTelemetryOptions options)
    {
        _config = config;
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    protected override void RegisterCoreTelemetry(IServiceCollection services, IConfiguration configuration,
                                                  IHostEnvironment environment) =>
        services.AddStatsDTelemetry((_config ?? throw new ArgumentNullException("config"))(configuration), _options);
}
