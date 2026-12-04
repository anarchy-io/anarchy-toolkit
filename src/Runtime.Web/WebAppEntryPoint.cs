using Anarchy.Toolkit.Runtime.Web.Composition;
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
public static partial class WebAppEntryPoint
{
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

    /// <summary>
    /// Honours <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> from the proxies and networks listed in
    /// <paramref name="options"/>, or from any proxy when both lists are empty (the default: a container behind a
    /// TLS-terminating load balancer in a trusted network). Apply the middleware with <c>app.UseToolkitForwardedHeaders()</c>
    /// before the rest of the pipeline.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="options">The trusted proxies and networks.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection ConfigureToolkitForwardedHeaders(IServiceCollection services,
                                                                      ContainerWebHostOptions options)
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

    /// <summary>
    /// The single entry point of a web application: runs the container host
    /// (<see cref="RunContainerWebHost{TStartup}(string[], Action{IConfigurationBuilder, IHostEnvironment})"/>) when
    /// the <paramref name="envVarNameRuntimeHost"/> environment variable is <paramref name="envVarValueContainerHost"/>
    /// (ignoring case), otherwise the local host (<see cref="RunWebHost{TStartup}(string[], int?, int?)"/>). Blocks
    /// until the host shuts down.
    /// </summary>
    /// <typeparam name="TStartup">The startup class.</typeparam>
    /// <param name="args">The process arguments.</param>
    /// <param name="localPortInsecure">The local HTTP port; defaults to <c>5000</c>.</param>
    /// <param name="localPortSecure">The local HTTPS port; defaults to <c>5001</c>.</param>
    /// <param name="envVarNameRuntimeHost">The environment variable that selects the host.</param>
    /// <param name="envVarValueContainerHost">The value of <paramref name="envVarNameRuntimeHost"/> that selects the container host.</param>
    /// <param name="options">The container options; defaults keep the existing behaviour.</param>
    public static void Run<TStartup>(
        string[] args,
        int? localPortInsecure = null,
        int? localPortSecure = null,
        string envVarNameRuntimeHost = "RUNTIME_HOST",
        string envVarValueContainerHost = "container",
        ContainerWebHostOptions? options = null
    ) where TStartup : class, IWebAppStartup
    {
        var localOptions = new WebHostOptions();
        localOptions.PortInsecure = localPortInsecure ?? localOptions.PortInsecure;
        localOptions.PortSecure = localPortSecure ?? localOptions.PortSecure;

        Run<TStartup>(args, localOptions, containerOptions: options, envVarNameRuntimeHost: envVarNameRuntimeHost,
            envVarValueContainerHost: envVarValueContainerHost);
    }

    /// <summary>
    /// The single entry point of a web application, as the overload with ports does, letting the caller customise
    /// either host's builder and add the application's own configuration sources to both.
    /// </summary>
    /// <typeparam name="TStartup">The startup class.</typeparam>
    /// <param name="args">The process arguments.</param>
    /// <param name="localOptions">The ports the local host listens on.</param>
    /// <param name="configureLocalWebHostBuilder">Customises the local web host builder first.</param>
    /// <param name="configureContainerWebApplicationBuilder">Customises the container's web application builder first.</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources, in either host.</param>
    /// <param name="containerOptions">The container options; defaults keep the existing behaviour.</param>
    /// <param name="envVarNameRuntimeHost">The environment variable that selects the host.</param>
    /// <param name="envVarValueContainerHost">The value of <paramref name="envVarNameRuntimeHost"/> that selects the container host.</param>
    public static void Run<TStartup>(
        string[] args,
        WebHostOptions localOptions,
        Action<IWebHostBuilder>? configureLocalWebHostBuilder = null,
        Action<WebApplicationBuilder>? configureContainerWebApplicationBuilder = null,
        Action<IConfigurationBuilder, IHostEnvironment>? configureAppConfiguration = null,
        ContainerWebHostOptions? containerOptions = null,
        string envVarNameRuntimeHost = "RUNTIME_HOST",
        string envVarValueContainerHost = "container"
    ) where TStartup : class, IWebAppStartup
    {
        ArgumentNullException.ThrowIfNull(localOptions);

        if (IsContainerHost(envVarNameRuntimeHost, envVarValueContainerHost))
        {
            RunContainerWebHost<TStartup>(args, configureContainerWebApplicationBuilder, configureAppConfiguration, containerOptions);
            return;
        }

        RunWebHost<TStartup>(args, localOptions, builder => {
            configureLocalWebHostBuilder?.Invoke(builder);
            if (configureAppConfiguration is not null)
            {
                builder.ConfigureAppConfiguration((context, configuration) => configureAppConfiguration(configuration, context.HostingEnvironment));
            }
        });
    }

    /// <summary>
    /// Whether the <paramref name="envVarNameRuntimeHost"/> environment variable selects the container host.
    /// </summary>
    /// <param name="envVarNameRuntimeHost">The environment variable that selects the host.</param>
    /// <param name="envVarValueContainerHost">The value that selects the container host, compared ignoring case.</param>
    /// <returns><see langword="true"/> to run the container host.</returns>
    public static bool IsContainerHost(string envVarNameRuntimeHost = "RUNTIME_HOST", string envVarValueContainerHost = "container") =>
        string.Equals(Environment.GetEnvironmentVariable(envVarNameRuntimeHost), envVarValueContainerHost, StringComparison.OrdinalIgnoreCase);
}
