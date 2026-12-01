using Anarchy.Toolkit.Bootstrap.Core.Service;
using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Bootstrap.Service.AppSecret;
using Anarchy.Toolkit.Bootstrap.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The registrations that <c>ModuleLibConfiguration</c> and <c>ModuleTelemetry</c> make on their own, as building
/// blocks for applications composing their startup without those modules.
/// </summary>
public static class BootstrapServiceCollectionExtensions
{
    /// <param name="services">The service collection.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// In local environments (<c>IsLocal()</c>), registers <see cref="InMemoryAppSecretService"/> as the
        /// <see cref="ISecretManagementService"/> when none is registered yet; elsewhere does nothing.
        /// </summary>
        /// <remarks>Register the real secret service first: this is only the local fallback.</remarks>
        /// <param name="environment">The host environment.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddLocalSecretManagementFallback(IHostEnvironment environment)
        {
            ArgumentNullException.ThrowIfNull(environment);

            if (environment.IsLocal())
            {
                services.TryAddSingleton<ISecretManagementService, InMemoryAppSecretService>();
            }

            return services;
        }

        /// <summary>Registers <see cref="ApplicationContext"/> as the <see cref="IApplicationContext"/>, with <c>TryAdd</c>.</summary>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddApplicationContext()
        {
            services.TryAddSingleton<IApplicationContext, ApplicationContext>();

            return services;
        }
    }
}
