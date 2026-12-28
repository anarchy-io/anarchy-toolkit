using Anarchy.Toolkit.Core.Service.Host;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary><see cref="IServiceCollection"/> extensions to register <see cref="IProcessSnapshotParticipant"/>s.</summary>
public static class ProcessSnapshotServiceCollectionExtensions
{
    /// <param name="services">The service collection to register into.</param>
    extension(IServiceCollection services)
    {
        /// <summary>Registers a singleton participant; repeated calls for the same type have no effect.</summary>
        /// <typeparam name="T">The participant type.</typeparam>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddProcessSnapshotParticipant<T>()
            where T : class, IProcessSnapshotParticipant
        {
            services.TryAddKeyedSingleton<T>(ProcessSnapshotParticipantRegistration<T>.Key);
            services.TryAddEnumerable(ServiceDescriptor.Singleton<ProcessSnapshotParticipantRegistration>(
                new ProcessSnapshotParticipantRegistration<T>()));
            return services;
        }

        /// <summary>
        /// Registers a participant built by <paramref name="factory"/>, for example one already registered as another
        /// service; repeated calls for the same type have no effect.
        /// </summary>
        /// <typeparam name="T">The participant type.</typeparam>
        /// <param name="factory">Provides the participant.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddProcessSnapshotParticipant<T>(Func<IServiceProvider, T> factory)
            where T : class, IProcessSnapshotParticipant
        {
            services.TryAddKeyedSingleton<T>(ProcessSnapshotParticipantRegistration<T>.Key, (sp, _) => factory(sp));
            services.TryAddEnumerable(ServiceDescriptor.Singleton<ProcessSnapshotParticipantRegistration>(
                new ProcessSnapshotParticipantRegistration<T>()));
            return services;
        }
    }
}
