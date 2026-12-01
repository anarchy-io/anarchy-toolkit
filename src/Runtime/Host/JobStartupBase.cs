using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.DependencyInjection;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Diagnostics.CodeAnalysis;

namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Generic startup base for Jobs and Workers. Composes the generic <see cref="DiFactory{TAppSettingsDiModule,TAppSettings}"/> registrations
/// and exposes a virtual hook for consumers to add their own services and domain modules.
/// </summary>
/// <remarks>
/// Instantiated by the host through its <c>(IHostEnvironment, IConfiguration)</c> constructor (see
/// <see cref="AppHostBuilder"/>), so derived classes must expose a public constructor with that signature.
/// </remarks>
/// <typeparam name="TAppSettingsDiModule">The module that binds and registers <typeparamref name="TAppSettings"/>.</typeparam>
/// <typeparam name="TAppSettings">The consumer's concrete application settings type.</typeparam>
/// <example>
/// <code language="csharp">
/// public sealed class Startup(IHostEnvironment environment, IConfiguration configuration)
///     : JobStartupBase&lt;ModuleAppSettings, AppSettings&gt;(environment, configuration)
/// {
///     protected override IServiceCollection ConfigureJobCustomServices(IServiceCollection services) =>
///         services.AddSingleton&lt;IOrderHandler, OrderHandler&gt;();
/// }
/// </code>
/// </example>
public abstract class JobStartupBase<TAppSettingsDiModule, TAppSettings> : IStartup
    where TAppSettingsDiModule : class, IAppSettingsDiModule<TAppSettings>, new()
    where TAppSettings : class, IAppSettings
{
    /// <summary>The application configuration.</summary>
    protected readonly IConfiguration Configuration;

    /// <summary>The host environment.</summary>
    protected readonly IHostEnvironment Environment;

    /// <summary>
    /// Initializes a new instance of the <see cref="JobStartupBase{TAppSettingsDiModule,TAppSettings}"/> class.
    /// </summary>
    /// <param name="environment">The host environment.</param>
    /// <param name="configuration">The application configuration.</param>
    [SuppressMessage("ReSharper", "ConvertToPrimaryConstructor")]
    protected JobStartupBase(IHostEnvironment environment, IConfiguration configuration)
    {
        Environment = environment;
        Configuration = configuration;
    }

    /// <summary>
    /// Registers settings, invokes <see cref="ConfigureJobCustomServices"/>, and fills in missing runtime defaults.
    /// </summary>
    /// <param name="services">The service collection to populate.</param>
    public void ConfigureServices(IServiceCollection services)
    {
        HostContext = services.FindAppHostContext();
        DiFactory<TAppSettingsDiModule, TAppSettings>.AddSettings(services, Configuration, Environment);
        var configured = ConfigureJobCustomServices(services);
        DiFactory<TAppSettingsDiModule, TAppSettings>.AddDefaults(configured);
    }

    /// <summary>
    /// The host this startup runs in, registered by the toolkit entry point; <see langword="null"/> before
    /// <see cref="ConfigureServices"/> runs or when the startup is used outside a toolkit entry point.
    /// </summary>
    protected IAppHostContext? HostContext { get; private set; }

    /// <summary>
    /// Override to register consumer-specific services and domain modules.
    /// </summary>
    /// <param name="services">The service collection to populate.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for fluent chaining.</returns>
    protected virtual IServiceCollection ConfigureJobCustomServices(IServiceCollection services)
    {
        return services;
    }
}
