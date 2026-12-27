using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Microsoft.Extensions.DependencyInjection;
using System.Data.Common;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary><see cref="IServiceCollection"/> extensions for provider modules registering connection pools.</summary>
public static class ConnectionPoolServiceCollectionExtensions
{
    /// <param name="services">The service collection to register into.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Clears the provider's <see cref="DbServiceKeys.Writer"/> and <see cref="DbServiceKeys.Reader"/> pools before a
        /// process snapshot and after a restore. Called by the provider modules; repeated calls have no effect.
        /// </summary>
        /// <typeparam name="TDbConnection">The provider's connection type.</typeparam>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddConnectionPoolSnapshotParticipant<TDbConnection>()
            where TDbConnection : DbConnection =>
            services.AddProcessSnapshotParticipant<ConnectionPoolSnapshotParticipant<TDbConnection>>();
    }
}
