using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;

namespace Anarchy.Toolkit.Runtime.Web;

/// <summary>
/// Entry points that run a toolkit web application as a self-hosted process (local Kestrel or container).
/// </summary>
/// <remarks>
/// For AWS Lambda hosting use <c>AwsWebAppEntryPointBase</c> from <c>Anarchy.Toolkit.Runtime.Web.Aws</c> instead.
/// </remarks>
/// <example>
/// <code language="csharp">
/// public static class Program
/// {
///     public static void Main(string[] args) =&gt; WebAppEntryPoint.RunWebHost&lt;Startup&gt;(args);
/// }
/// </code>
/// </example>
public static class WebAppEntryPoint
{
    /// <summary>
    /// Default HTTP port the container host listens on. Matches the port expected by the ECS
    /// <c>PrivateServiceSolution</c> container/target-group health checks (see Anarchy.Cdk.Ecs).
    /// </summary>
    private const int DefaultContainerPort = 3000;

    /// <summary>
    /// Builds and runs a generic host with Kestrel listening on <c>localhost</c> over HTTP and HTTPS, using
    /// <typeparamref name="TStartup"/> as the startup class. Blocks until the host shuts down.
    /// </summary>
    /// <remarks>
    /// Intended for local development. Uses <see cref="Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder(string[])"/> with the content root
    /// set to <see cref="AppContext.BaseDirectory"/>. Ports default to <c>5000</c> (HTTP) and <c>5001</c> (HTTPS).
    /// </remarks>
    /// <typeparam name="TStartup">The startup class.</typeparam>
    /// <param name="args">The process arguments.</param>
    /// <param name="portInsecure">The HTTP port; defaults to <c>5000</c>.</param>
    /// <param name="portSecure">The HTTPS port; defaults to <c>5001</c>.</param>
    public static void RunWebHost<TStartup>(
        string[] args,
        int? portInsecure = null,
        int? portSecure = null) where TStartup : class, IWebAppStartup
    {
        var options = new WebHostOptions();
        options.PortInsecure = portInsecure ?? options.PortInsecure;
        options.PortSecure = portSecure ?? options.PortSecure;

        RunWebHost<TStartup>(args, options);
    }

    /// <summary>
    /// Builds and runs a generic host with Kestrel listening on <c>localhost</c> over HTTP and HTTPS, letting
    /// <paramref name="configureWebHostBuilder"/> customise the web host builder first. Blocks until the host shuts down.
    /// </summary>
    /// <remarks>
    /// The hook runs before the toolkit registers its own callbacks, so what it registers (e.g.
    /// <c>AppEnvironments.Attach</c>, configuration sources) runs before the toolkit first evaluates the environment.
    /// <see cref="HostKind.Web"/> is registered as <see cref="IAppHostContext"/> (with <c>TryAdd</c>) before the
    /// startup's <c>ConfigureServices</c>.
    /// </remarks>
    /// <typeparam name="TStartup">The startup class.</typeparam>
    /// <param name="args">The process arguments.</param>
    /// <param name="options">The ports to listen on.</param>
    /// <param name="configureWebHostBuilder">Customises the web host builder first.</param>
    public static void RunWebHost<TStartup>(
        string[] args,
        WebHostOptions options,
        Action<IWebHostBuilder>? configureWebHostBuilder = null) where TStartup : class, IWebAppStartup
    {
        BuildWebHost<TStartup>(args, options, configureWebHostBuilder).Run();
    }

    /// <summary>
    /// Creates the local host builder that <see cref="RunWebHost{TStartup}(string[], WebHostOptions, Action{IWebHostBuilder})"/>
    /// builds and runs, so a program can add to it before building.
    /// </summary>
    /// <remarks>
    /// Steps: <see cref="Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder(string[])"/> with the content root at
    /// <see cref="AppContext.BaseDirectory"/>, then in the web host: <paramref name="configureWebHostBuilder"/>,
    /// <c>TryAddAppHostContext(HostKind.Web)</c>, <c>UseStartup&lt;TStartup&gt;()</c> and
    /// <see cref="ConfigureToolkitKestrel"/>.
    /// </remarks>
    /// <typeparam name="TStartup">The startup class.</typeparam>
    /// <param name="args">The process arguments.</param>
    /// <param name="options">The ports to listen on.</param>
    /// <param name="configureWebHostBuilder">Customises the web host builder first.</param>
    /// <returns>The host builder, not built yet.</returns>
    public static IHostBuilder CreateWebHostBuilder<TStartup>(
        string[] args,
        WebHostOptions options,
        Action<IWebHostBuilder>? configureWebHostBuilder = null) where TStartup : class, IWebAppStartup
    {
        ArgumentNullException.ThrowIfNull(options);

        return Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder(args)
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureWebHostDefaults(builderWebHost => {
                configureWebHostBuilder?.Invoke(builderWebHost);
                builderWebHost.ConfigureServices(services => services.TryAddAppHostContext(HostKind.Web));
                builderWebHost.UseStartup<TStartup>();
                ConfigureToolkitKestrel(builderWebHost, options);
            });
    }

    /// <summary>
    /// Makes Kestrel listen on <c>localhost</c> over HTTP (<see cref="WebHostOptions.PortInsecure"/>) and HTTPS
    /// (<see cref="WebHostOptions.PortSecure"/>), as the local host does.
    /// </summary>
    /// <param name="builder">The web host builder.</param>
    /// <param name="options">The ports.</param>
    /// <returns>The web host builder, for chaining.</returns>
    public static IWebHostBuilder ConfigureToolkitKestrel(IWebHostBuilder builder, WebHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(options);
        var (portInsecure, portSecure) = (options.PortInsecure, options.PortSecure);

        return builder.ConfigureKestrel(kestrel => {
            kestrel.ListenLocalhost(portInsecure);
            kestrel.ListenLocalhost(portSecure, x => x.UseHttps());
        });
    }

    internal static IHost BuildWebHost<TStartup>(
        string[] args,
        WebHostOptions options,
        Action<IWebHostBuilder>? configureWebHostBuilder) where TStartup : class, IWebAppStartup =>
        CreateWebHostBuilder<TStartup>(args, options, configureWebHostBuilder).Build();

    /// <summary>
    /// Runs the web application as a long-lived container process listening on all interfaces
    /// (<c>0.0.0.0</c>) over plain HTTP. This is the entry point used when the application is
    /// published as an ECS Fargate service behind an internal load balancer.
    /// </summary>
    /// <remarks>
    /// Configuration mirrors the AWS Lambda entry point: the application's own sources (e.g. the AWS
    /// Systems Manager Parameter Store) added by <paramref name="configureAppConfiguration"/>, followed by
    /// environment variables. The listening port can be
    /// overridden with the <c>PORT</c> environment variable; it defaults to
    /// <c>3000</c>. The health endpoints (<c>UseToolkitHealthEndpoints</c>: <c>/health/instance</c>,
    /// <c>/health/services</c>, <c>/health/status</c>) are served for the container and load-balancer health checks,
    /// whatever the startup's pipeline. Forwarded headers
    /// (<c>X-Forwarded-For</c>, <c>X-Forwarded-Proto</c>) are honoured from any proxy, since the container is
    /// expected to run behind a TLS-terminating load balancer in a trusted network. The startup is instantiated
    /// via its (<see cref="IWebHostEnvironment"/>, <see cref="IConfiguration"/>) constructor. Blocks until shutdown.
    /// </remarks>
    /// <typeparam name="TStartup">The startup class.</typeparam>
    /// <param name="args">The process arguments.</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    public static void RunContainerWebHost<TStartup>(
        string[] args,
        Action<IConfigurationBuilder, IHostEnvironment>? configureAppConfiguration = null)
        where TStartup : class, IWebAppStartup
    {
        RunContainerWebHost<TStartup>(args, null, configureAppConfiguration);
    }

    /// <summary>
    /// Runs the web application as a long-lived container process, letting
    /// <paramref name="configureWebApplicationBuilder"/> customise the builder first. Blocks until shutdown.
    /// </summary>
    /// <remarks>
    /// The hook runs right after the builder is created, before <paramref name="configureAppConfiguration"/> and
    /// before the toolkit first evaluates the environment: the place for <c>AppEnvironments.Configure</c>/<c>Attach</c>,
    /// extra configuration sources or logging. <see cref="HostKind.Container"/> is registered as
    /// <see cref="IAppHostContext"/> (with <c>TryAdd</c>) before the startup's <c>ConfigureServices</c>. Otherwise it
    /// behaves as <see cref="RunContainerWebHost{TStartup}(string[], Action{IConfigurationBuilder, IHostEnvironment})"/>,
    /// with the port and trusted proxies taken from <paramref name="options"/>.
    /// </remarks>
    /// <typeparam name="TStartup">The startup class.</typeparam>
    /// <param name="args">The process arguments.</param>
    /// <param name="configureWebApplicationBuilder">Customises the web application builder first.</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <param name="options">The container options; defaults keep the existing behaviour.</param>
    public static void RunContainerWebHost<TStartup>(
        string[] args,
        Action<WebApplicationBuilder>? configureWebApplicationBuilder,
        Action<IConfigurationBuilder, IHostEnvironment>? configureAppConfiguration,
        ContainerWebHostOptions? options = null)
        where TStartup : class, IWebAppStartup
    {
        BuildContainerWebHost<TStartup>(args, configureWebApplicationBuilder, configureAppConfiguration, options).Run();
    }

    /// <summary>
    /// Creates the container's <see cref="WebApplicationBuilder"/> without a startup and before <c>Build</c>, so a
    /// program can compose its own container host.
    /// </summary>
    /// <remarks>
    /// Steps: <see cref="WebApplication.CreateBuilder(WebApplicationOptions)"/> with the content root at
    /// <see cref="AppContext.BaseDirectory"/>, <paramref name="configureWebApplicationBuilder"/>,
    /// <paramref name="configureAppConfiguration"/>, environment variables, listening on <c>http://0.0.0.0:{port}</c>
    /// (<see cref="ContainerWebHostOptions.Port"/>, else <see cref="ResolveContainerPort"/>),
    /// <see cref="ConfigureToolkitForwardedHeaders"/> and <c>TryAddAppHostContext(HostKind.Container)</c>. After
    /// <c>Build</c>, call <c>app.UseToolkitForwardedHeaders()</c> first, then <c>app.UseToolkitHealthEndpoints()</c>.
    /// </remarks>
    /// <param name="args">The process arguments.</param>
    /// <param name="configureWebApplicationBuilder">Customises the builder first.</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <param name="options">The container options; defaults keep the existing behaviour.</param>
    /// <returns>The builder.</returns>
    public static WebApplicationBuilder CreateContainerBuilder(
        string[] args,
        Action<WebApplicationBuilder>? configureWebApplicationBuilder = null,
        Action<IConfigurationBuilder, IHostEnvironment>? configureAppConfiguration = null,
        ContainerWebHostOptions? options = null)
    {
        var resolved = options ?? new ContainerWebHostOptions();
        var port = resolved.Port ?? ResolveContainerPort();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });

        configureWebApplicationBuilder?.Invoke(builder);
        configureAppConfiguration?.Invoke(builder.Configuration, builder.Environment);
        builder.Configuration.AddEnvironmentVariables();

        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
        ConfigureToolkitForwardedHeaders(builder.Services, resolved);
        builder.Services.TryAddAppHostContext(HostKind.Container);

        return builder;
    }

    /// <summary>
    /// Honours <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> from the proxies and networks listed in
    /// <paramref name="options"/>, or from any proxy when both lists are empty (the default: a container behind a
    /// TLS-terminating load balancer in a trusted network). Apply the middleware with <c>app.UseToolkitForwardedHeaders()</c>
    /// before the rest of the pipeline.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="options">The trusted proxies and networks.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection ConfigureToolkitForwardedHeaders(IServiceCollection services, ContainerWebHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        // The container runs plain HTTP behind a TLS-terminating load balancer. Honour the X-Forwarded-Proto /
        // X-Forwarded-For headers it sets so ASP.NET Core reconstructs the original HTTPS scheme. The load balancer and
        // tasks live in trusted private subnets, so the allow-lists are cleared rather than enumerating ephemeral IPs,
        // unless the options list the trusted proxies or networks.
        return services.Configure<ForwardedHeadersOptions>(forwarded => {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            forwarded.KnownIPNetworks.Clear();
            forwarded.KnownProxies.Clear();
            foreach (var proxy in options.KnownProxies)
            {
                forwarded.KnownProxies.Add(proxy);
            }

            foreach (var network in options.KnownIPNetworks)
            {
                forwarded.KnownIPNetworks.Add(network);
            }
        });
    }

    internal static WebApplication BuildContainerWebHost<TStartup>(
        string[] args,
        Action<WebApplicationBuilder>? configureWebApplicationBuilder,
        Action<IConfigurationBuilder, IHostEnvironment>? configureAppConfiguration,
        ContainerWebHostOptions? options)
        where TStartup : class, IWebAppStartup
    {
        var builder = CreateContainerBuilder(args, configureWebApplicationBuilder, configureAppConfiguration, options);

        var startup = (TStartup)Activator.CreateInstance(typeof(TStartup), builder.Environment, builder.Configuration)!;
        startup.ConfigureServices(builder.Services);

        var app = builder.Build();

        // Must run before the startup pipeline (which invokes UseHttpsRedirection and the auth
        // middleware) so downstream middleware observes the forwarded scheme.
        app.UseToolkitForwardedHeaders();

        app.UseToolkitHealthEndpoints();

        startup.Configure(app);

        return app;
    }

    /// <summary>The container's port: the <c>PORT</c> environment variable when it is a positive number, else <c>3000</c>.</summary>
    /// <returns>The port.</returns>
    public static int ResolveContainerPort()
    {
        var rawPort = Environment.GetEnvironmentVariable("PORT");

        return int.TryParse(rawPort, out var parsedPort) && parsedPort > 0
            ? parsedPort
            : DefaultContainerPort;
    }
}
