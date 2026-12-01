using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Workers.DependencyInjection.Module;

/// <summary>
/// Registers the heartbeat with the options the caller supplies (or the defaults).
/// </summary>
/// <remarks>Equivalent to calling <c>AddHeartbeat(configure)</c>; it reads no configuration section of its own.</remarks>
/// <param name="configure">Builds the options from the configuration; <see langword="null"/> for the defaults.</param>
public sealed class ModuleHeartbeat(Func<IConfiguration, HeartbeatOptions>? configure = null) : IDependencyInjectionModule
{
    /// <inheritdoc />
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment) =>
        services.AddHeartbeat(configure);
}
