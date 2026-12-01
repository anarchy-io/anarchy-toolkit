using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Endpoints;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MicrosoftHealthChecks = Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Anarchy.Toolkit.Core.Health.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registers toolkit health checks, Microsoft health checks and the health endpoint defaults.
/// </summary>
/// <remarks>
/// Health checks are <see cref="IHealthCheck"/> services registered <b>scoped</b>; every runner (the web
/// middleware, the worker health API) resolves them from a new scope per request, so checks may depend on scoped
/// services such as database connections. Registrations add up: database, application and Microsoft checks all
/// run.
/// </remarks>
/// <example>
/// <code language="csharp">
/// services
///     .AddHealthCheck&lt;PaymentsApiHealthCheck&gt;()
///     .AddMicrosoftHealthCheck&lt;RedisHealthCheck&gt;("redis")
///     .AddToolkitHealthEndpoints(options =&gt; options.ServicesPath = "/health/service");
/// </code>
/// </example>
public static class HealthServiceCollectionExtensions
{
    /// <param name="services">The service collection.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Adds <typeparamref name="TCheck"/> as a scoped <see cref="IHealthCheck"/> (once per implementation type).
        /// </summary>
        /// <typeparam name="TCheck">The health check.</typeparam>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddHealthCheck<TCheck>()
            where TCheck : class, IHealthCheck
        {
            services.TryAddEnumerable(ServiceDescriptor.Scoped<IHealthCheck, TCheck>());

            return services;
        }

        /// <summary>
        /// Adds a <c>Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck</c> as a scoped toolkit
        /// <see cref="IHealthCheck"/> through <see cref="MicrosoftHealthCheckAdapter"/>.
        /// </summary>
        /// <remarks><typeparamref name="TCheck"/> is registered scoped with <c>TryAdd</c> and built by the container.</remarks>
        /// <typeparam name="TCheck">The Microsoft health check.</typeparam>
        /// <param name="name">The name shown in the report.</param>
        /// <param name="timeout">Optional timeout passed to the check's registration.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddMicrosoftHealthCheck<TCheck>(string name, TimeSpan? timeout = null)
            where TCheck : class, MicrosoftHealthChecks.IHealthCheck
        {
            if (IsMicrosoftHealthCheckRegistered(services, name))
            {
                return services;
            }

            services.AddSingleton(new MicrosoftHealthCheckRegistration(name));
            services.TryAddScoped<TCheck>();
            services.AddScoped<IHealthCheck>(provider =>
                new MicrosoftHealthCheckAdapter(name, provider.GetRequiredService<TCheck>(), timeout));

            return services;
        }

        /// <summary>
        /// Adds a Microsoft health check built by <paramref name="factory"/> as a scoped toolkit
        /// <see cref="IHealthCheck"/>.
        /// </summary>
        /// <param name="name">The name shown in the report.</param>
        /// <param name="factory">Builds the check from the request's scope.</param>
        /// <param name="timeout">Optional timeout passed to the check's registration.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddMicrosoftHealthCheck(string name,
                                                          Func<IServiceProvider, MicrosoftHealthChecks.IHealthCheck> factory,
                                                          TimeSpan? timeout = null)
        {
            ArgumentNullException.ThrowIfNull(factory);
            if (IsMicrosoftHealthCheckRegistered(services, name))
            {
                return services;
            }

            services.AddSingleton(new MicrosoftHealthCheckRegistration(name));
            services.AddScoped<IHealthCheck>(provider =>
                new MicrosoftHealthCheckAdapter(name, factory(provider), timeout));

            return services;
        }

        /// <summary>
        /// Adds the health endpoint defaults with <c>TryAdd</c>: <see cref="DefaultHealthResponseWriter"/> as the
        /// singleton <see cref="IHealthResponseWriter"/>, and <see cref="HealthEndpointOptions"/>.
        /// </summary>
        /// <param name="configure">Optionally changes the paths or <see cref="HealthEndpointOptions.ExposeDetails"/>.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddToolkitHealthEndpoints(Action<HealthEndpointOptions>? configure = null)
        {
            services.TryAddSingleton<IHealthResponseWriter, DefaultHealthResponseWriter>();
            var options = services.AddOptions<HealthEndpointOptions>();
            if (configure is not null)
            {
                options.Configure(configure);
            }

            return services;
        }
    }

    private static bool IsMicrosoftHealthCheckRegistered(IServiceCollection services, string name) =>
        services.Any(descriptor => descriptor.ServiceType == typeof(MicrosoftHealthCheckRegistration)
                                   && descriptor.ImplementationInstance is MicrosoftHealthCheckRegistration registration
                                   && string.Equals(registration.Name, name, StringComparison.Ordinal));

    private sealed record MicrosoftHealthCheckRegistration(string Name);
}
