using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web.Composition;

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
        BuildWebHost<TStartup>(args, options, configureWebHostBuilder)
            .Run();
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

    internal static IHost BuildWebHost<TStartup>(
        string[] args,
        WebHostOptions options,
        Action<IWebHostBuilder>? configureWebHostBuilder) where TStartup : class, IWebAppStartup
    {
        return CreateWebHostBuilder<TStartup>(args, options, configureWebHostBuilder)
            .Build();
    }
}
