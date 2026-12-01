using Anarchy.Toolkit.Runtime.Host;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension members for <see cref="IServiceCollection"/> that register and read the <see cref="IAppHostContext"/>.
/// </summary>
public static class AppHostContextServiceCollectionExtensions
{
    /// <param name="services">The service collection.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers an <see cref="IAppHostContext"/> of the given kind unless one is already registered.
        /// </summary>
        /// <param name="kind">The kind of host.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection TryAddAppHostContext(HostKind kind)
        {
            services.TryAddSingleton<IAppHostContext>(new AppHostContext(kind));
            return services;
        }

        /// <summary>
        /// Returns the <see cref="IAppHostContext"/> registered as an instance, so a startup can branch on the host
        /// while it registers services; <see langword="null"/> when none is registered or it is built by a factory.
        /// </summary>
        /// <returns>The registered host context, or <see langword="null"/>.</returns>
        public IAppHostContext? FindAppHostContext()
        {
            return services
                .LastOrDefault(descriptor => descriptor.ServiceType == typeof(IAppHostContext) && !descriptor.IsKeyedService)
                ?.ImplementationInstance as IAppHostContext;
        }
    }
}
