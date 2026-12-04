using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;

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
public static partial class WebAppEntryPoint
{
    /// <summary>
    /// Default HTTP port the container host listens on. Matches the port expected by the ECS
    /// <c>PrivateServiceSolution</c> container/target-group health checks (see Anarchy.Cdk.Ecs).
    /// </summary>
    private const int DefaultContainerPort = 3000;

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
        BuildContainerWebHost<TStartup>(args, configureWebApplicationBuilder, configureAppConfiguration, options)
            .Run();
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

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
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

        return int.TryParse(rawPort, out var parsedPort) && parsedPort > 0 ? parsedPort : DefaultContainerPort;
    }
}
