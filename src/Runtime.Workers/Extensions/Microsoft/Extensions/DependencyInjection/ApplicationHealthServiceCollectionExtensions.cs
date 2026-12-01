using Anarchy.Toolkit.Core.Health.Endpoints;
using Anarchy.Toolkit.Core.Health.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Health.Service.Health;
using Anarchy.Toolkit.Core.Health.Status;
using Anarchy.Toolkit.Runtime.Workers.Service.Health;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Reflection;

namespace Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers the services behind the application health endpoints and the worker health-check host.
/// </summary>
/// <remarks>
/// Besides <see cref="IBuildMetadata"/>, the required services are added only if not yet registered: a singleton
/// <see cref="ApplicationInformation"/>, a transient <see cref="ApplicationHealthApi"/> and the health endpoint
/// defaults (<see cref="IHealthResponseWriter"/>, <see cref="HealthEndpointOptions"/>). The
/// <see cref="ApplicationHealthApi"/> runs every scoped <c>IHealthCheck</c> of the scope it is resolved from (plus a
/// legacy <c>IReadOnlyCollection&lt;IHealthCheck&gt;</c> registration, see <c>GetHealthChecks</c>).
/// </remarks>
/// <example>
/// <code language="csharp">
/// services.AddServiceHealthCheckWorker(typeof(Program).Assembly);
/// </code>
/// </example>
public static class ApplicationHealthServiceCollectionExtensions
{
    /// <param name="services">The service collection.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Inject a singleton instance of <see cref="IBuildMetadata"/> and the required services to Health check service
        /// </summary>
        /// <typeparam name="TImplementation">The <see cref="IBuildMetadata"/> implementation.</typeparam>
        public void AddApplicationHealthEndpoints<TImplementation>()
            where TImplementation : class, IBuildMetadata
        {
            services.TryAddSingleton<IBuildMetadata, TImplementation>();
            services.AddApplicationHealthCore();
        }

        /// <summary>
        /// Inject a singleton instance of <see cref="IBuildMetadata"/> and the required services to Health check service
        /// </summary>
        /// <remarks>Uses <see cref="BuildMetadataFromEmbeddedResource"/> for <paramref name="assembly"/>.</remarks>
        /// <param name="assembly">The assembly containing the embedded build metadata (normally the application's own).</param>
        public void AddApplicationHealthEndpoints(Assembly assembly)
        {
            services.TryAddSingleton<IBuildMetadata>(_ => new BuildMetadataFromEmbeddedResource(assembly));
            services.AddApplicationHealthCore();
        }

        /// <summary>
        /// Registers the <see cref="ServiceHealthCheckWorker"/> and the health endpoints it serves, reading the build
        /// metadata embedded in <paramref name="assembly"/> (normally the worker application's own assembly).
        /// </summary>
        /// <remarks>
        /// The worker reads its port from <see cref="Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api.IWorkerHealthCheckAppSettings"/>,
        /// which must be registered.
        /// </remarks>
        /// <param name="assembly">The assembly containing the embedded build metadata.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddServiceHealthCheckWorker(Assembly assembly)
        {
            services.AddApplicationHealthEndpoints(assembly);
            services.AddHostedService<ServiceHealthCheckWorker>();

            return services;
        }

        /// <summary>
        /// Registers the health endpoints for in-process hosting: no second host and no
        /// <see cref="ServiceHealthCheckWorker"/>. Serve them from the application's own host with
        /// <c>UseInProcessApplicationHealth</c> on the host builder, or <c>app.UseApplicationHealthEndpoints()</c> in an
        /// existing web pipeline; they share the application's DI container, logging and telemetry.
        /// </summary>
        /// <param name="assembly">The assembly containing the embedded build metadata.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddInProcessApplicationHealth(Assembly assembly)
        {
            services.AddApplicationHealthEndpoints(assembly);

            return services;
        }

        /// <summary>
        /// Registers what every application health host needs, without <see cref="IBuildMetadata"/>: the health endpoint
        /// defaults (<c>AddToolkitHealthEndpoints</c>), <see cref="ApplicationInformation"/> (singleton) and
        /// <see cref="ApplicationHealthApi"/> (transient, so each request's scope runs fresh scoped checks), all with
        /// <c>TryAdd</c>.
        /// </summary>
        /// <remarks>The <c>AddApplicationHealthEndpoints</c> overloads call it after registering the build metadata.</remarks>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddApplicationHealthCore()
        {
            services.AddToolkitHealthEndpoints();
            services.TryAddSingleton<ApplicationInformation>();
            services.TryAddTransient<ApplicationHealthApi>(provider => new ApplicationHealthApi(
                provider.GetHealthChecks(),
                provider.GetRequiredService<ApplicationInformation>(),
                provider.GetService<IHealthResponseWriter>(),
                provider.GetService<IOptions<HealthEndpointOptions>>(),
                provider.GetService<IHostEnvironment>()));

            return services;
        }
    }
}
