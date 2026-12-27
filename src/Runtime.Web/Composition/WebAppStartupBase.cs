using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.DependencyInjection;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Service.Worker;

namespace Anarchy.Toolkit.Runtime.Web.Composition;

/// <summary>
/// Base class for ASP.NET Core startups of toolkit web applications. Builds the dependency injection container from
/// the consumer's application settings module and registers controllers, JSON serialization and response compression.
/// </summary>
/// <remarks>
/// <para>
/// Instances are created by the host (<see cref="Anarchy.Toolkit.Runtime.Web.WebAppEntryPoint"/> or
/// <c>AwsWebAppEntryPointBase</c> from <c>Anarchy.Toolkit.Runtime.Web.Aws</c>), which calls <see cref="ConfigureServices"/> and then
/// <see cref="Configure"/>. Derived classes must expose a constructor taking
/// (<see cref="IWebHostEnvironment"/>, <see cref="IConfiguration"/>).
/// </para>
/// <para>
/// <see cref="ConfigureServices"/> registers settings, calls <see cref="ConfigureWebCustomServices"/>, adds the
/// remaining runtime defaults, then adds compression and controllers with Newtonsoft
/// (multi-case contract resolver) and System.Text.Json (no naming policy plus the toolkit converters in
/// <c>Anarchy.Toolkit.Runtime.Web.Presentation.Converter.Json</c>).
/// </para>
/// <para>
/// Most REST APIs should derive from
/// <see cref="Anarchy.Toolkit.Runtime.Web.Composition.Startup.RestApiWebAppStartupBase{TAppSettingsDiModule, TAppSettings}"/> instead.
/// </para>
/// </remarks>
/// <typeparam name="TAppSettingsDiModule">The DI module that binds and registers <typeparamref name="TAppSettings"/>.</typeparam>
/// <typeparam name="TAppSettings">The application settings type.</typeparam>
/// <param name="environment">The web hosting environment.</param>
/// <param name="configuration">The application configuration.</param>
public abstract class WebAppStartupBase<TAppSettingsDiModule, TAppSettings>(
    IWebHostEnvironment environment,
    IConfiguration configuration) : IWebAppStartup
    where TAppSettingsDiModule : class, IAppSettingsDiModule<TAppSettings>, new()
    where TAppSettings : class, IAppSettings
{
    /// <summary>The hosting environment the application runs in.</summary>
    protected readonly IHostEnvironment Environment = environment;
    /// <summary>The application configuration.</summary>
    protected readonly IConfiguration Configuration = configuration;

    /// <summary>The API display name, used e.g. in the Swagger title of <c>Anarchy.Toolkit.Runtime.Web.Swagger</c>.</summary>
    protected abstract string ApiName { get; }

    /// <summary>
    /// The host this startup runs in, registered by the toolkit entry point; <see langword="null"/> before
    /// <see cref="ConfigureServices"/> runs or when the startup is used outside a toolkit entry point.
    /// </summary>
    protected IAppHostContext? HostContext { get; private set; }

    /// <summary>
    /// Hook to register additional services after the application DI module has been built.
    /// </summary>
    /// <remarks>
    /// The base implementation registers <see cref="Anarchy.Toolkit.Runtime.Web.Service.Worker.StartupUrlLoggerWorker"/> in the
    /// <c>Development</c> environment. Overrides should call the base implementation.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection, for chaining.</returns>
    protected virtual IServiceCollection ConfigureWebCustomServices(IServiceCollection services)
    {
        if (Environment.IsDevelopment())
        {
            services.AddHostedService<StartupUrlLoggerWorker>();
        }

        return services;
    }

    /// <summary>
    /// Hook for framework services that need the MVC builder (formatters, filters, API versioning) or that must be
    /// added after the toolkit's controllers and JSON options. The base implementation does nothing.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="mvcBuilder">The MVC builder returned by <c>AddToolkitControllers</c>.</param>
    protected virtual void ConfigureFrameworkServices(IServiceCollection services, IMvcBuilder mvcBuilder)
    {
    }

    // This method gets called by the runtime. Use this method to add services to the container
    /// <summary>
    /// Registers the application services, controllers, JSON serialization and response compression.
    /// </summary>
    /// <remarks>
    /// Order: <c>DiFactory.AddSettings</c>, <see cref="ConfigureWebCustomServices"/>, <c>DiFactory.AddDefaults</c>,
    /// <c>AddToolkitExceptionHandling</c>, <c>AddToolkitRequestLogging</c>, <c>AddCompressionProviders</c>,
    /// <c>AddToolkitControllers</c>, <c>AddToolkitNewtonsoft</c>, <c>AddToolkitJsonOptions</c>, then <see cref="ConfigureFrameworkServices"/>.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    public void ConfigureServices(IServiceCollection services)
    {
        HostContext = services.FindAppHostContext();
        DiFactory<TAppSettingsDiModule, TAppSettings>.AddSettings(services, Configuration, Environment);
        var configured = ConfigureWebCustomServices(services);
        var mvcBuilder = DiFactory<TAppSettingsDiModule, TAppSettings>.AddDefaults(configured)
            .AddToolkitExceptionHandling()
            .AddToolkitRequestLogging()
            .AddCompressionProviders()
            .AddToolkitControllers()
            .AddToolkitNewtonsoft()
            .AddToolkitJsonOptions();

        ConfigureFrameworkServices(configured, mvcBuilder);
    }

    // This method gets called by the runtime. Use this method to configure the HTTP request pipeline
    /// <inheritdoc/>
    public abstract void Configure(IApplicationBuilder app);
}
