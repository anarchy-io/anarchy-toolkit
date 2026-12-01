using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using System.Reflection;

namespace Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.Hosting;

/// <summary>
/// Serves a worker's health endpoints from the worker's own host (in-process health), instead of the self-hosted
/// second host started by <c>AddServiceHealthCheckWorker</c>.
/// </summary>
/// <remarks>
/// In-process health is opt-in; the self-hosted health API stays the default. It suits containers (ECS), where the
/// endpoints should share the application's DI container, configuration, logging and telemetry, and systemd
/// integration is not wanted. The endpoints are anonymous and answer <c>404</c> to any other path.
/// </remarks>
/// <example>
/// <code language="csharp">
/// Host.CreateDefaultBuilder(args)
///     .ConfigureServices(services =&gt; services.AddHostedService&lt;MyWorker&gt;())
///     .UseInProcessApplicationHealth(typeof(Program).Assembly, port: 8081)
///     .Build()
///     .Run();
/// </code>
/// </example>
public static class ApplicationHealthHostBuilderExtensions
{
    /// <param name="builder">The worker's host builder.</param>
    extension(IHostBuilder builder)
    {
        /// <summary>
        /// Adds a Kestrel listener on <c>http://*:{port}</c> to the worker's host that serves the health endpoints,
        /// and registers them with <c>AddInProcessApplicationHealth</c>.
        /// </summary>
        /// <param name="assembly">The assembly containing the embedded build metadata.</param>
        /// <param name="port">The TCP port to listen on.</param>
        /// <returns>The host builder, for chaining.</returns>
        public IHostBuilder UseInProcessApplicationHealth(Assembly assembly, int port)
        {
            ArgumentNullException.ThrowIfNull(assembly);

            return builder
                .ConfigureServices(services => services.AddInProcessApplicationHealth(assembly))
                .ConfigureWebHost(web => web
                    .UseKestrel()
                    .UseUrls($"http://*:{port}")
                    .Configure(app => app
                        .UseApplicationHealthEndpoints()
                        .Run(context => {
                            context.Response.StatusCode = StatusCodes.Status404NotFound;
                            return Task.CompletedTask;
                        })));
        }
    }
}
