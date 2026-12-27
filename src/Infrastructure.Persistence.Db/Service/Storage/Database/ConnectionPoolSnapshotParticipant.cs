using Anarchy.Toolkit.Core.Service.Host;
using Microsoft.Extensions.DependencyInjection;
using System.Data.Common;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;

/// <summary>
/// Clears the writer and reader connection pools of one provider around a process snapshot. Pools are resolved only
/// then, so registering it creates none; a replaced pool that is not a participant has its idle connections destroyed.
/// </summary>
/// <typeparam name="TDbConnection">The provider's connection type.</typeparam>
/// <param name="services">Resolves the keyed pools.</param>
internal sealed class ConnectionPoolSnapshotParticipant<TDbConnection>(IServiceProvider services) : IProcessSnapshotParticipant
    where TDbConnection : DbConnection
{
    public int Order => IProcessSnapshotParticipant.ResourceOrder;

    public Task BeforeSnapshotAsync() => ForEachPoolAsync(participant => participant.BeforeSnapshotAsync());

    public Task AfterRestoreAsync() => ForEachPoolAsync(participant => participant.AfterRestoreAsync());

    private async Task ForEachPoolAsync(Func<IProcessSnapshotParticipant, Task> run)
    {
        try
        {
            await RunAsync(DbServiceKeys.Writer, run);
        }
        finally
        {
            await RunAsync(DbServiceKeys.Reader, run);
        }
    }

    private Task RunAsync(string key, Func<IProcessSnapshotParticipant, Task> run) =>
        services.GetKeyedService<IDbConnectionPool<TDbConnection>>(key) switch
        {
            IProcessSnapshotParticipant participant => run(participant),
            { } pool => pool.DestroyAsync(),
            null => Task.CompletedTask
        };
}
