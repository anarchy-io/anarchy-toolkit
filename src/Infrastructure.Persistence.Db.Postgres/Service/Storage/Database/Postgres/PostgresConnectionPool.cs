using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Npgsql;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Service.Storage.Database.Postgres;

/// <summary>
/// PostgreSQL connection pool for one instance type (reader or writer), built on
/// <see cref="Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.DbConnectionPoolBase{TDbConnection}"/>.
/// </summary>
/// <remarks>
/// Session settings such as the time zone are part of the Npgsql connection string, so no per-session setup is needed.
/// Registered as a keyed singleton (<c>"writer"</c>/<c>"reader"</c>) by <c>ModulePostgres</c>.
/// </remarks>
/// <param name="instanceType">The instance type the pool connects to.</param>
/// <param name="connectionString">Builds the connection string for <paramref name="instanceType"/>.</param>
/// <param name="telemetry">Application telemetry used for metrics, if any.</param>
/// <param name="poolKey">Service key the pool is registered under, recorded as the <c>pool</c> metric tag, if any.</param>
public class PostgresConnectionPool(
    DataStorageInstanceType instanceType,
    PostgresConnectionString connectionString,
    AppTelemetry? telemetry,
    string? poolKey)
    : DbConnectionPoolBase<NpgsqlConnection>(instanceType, connectionString.Value(instanceType), telemetry, poolKey)
{
    /// <summary>Creates a pool that records no metrics.</summary>
    /// <param name="instanceType">The instance type the pool connects to.</param>
    /// <param name="connectionString">Builds the connection string for <paramref name="instanceType"/>.</param>
    public PostgresConnectionPool(DataStorageInstanceType instanceType, PostgresConnectionString connectionString)
        : this(instanceType, connectionString, null, null)
    {
    }

    /// <inheritdoc/>
    protected override NpgsqlConnection CreateConnection(string connectionString)
    {
        return new NpgsqlConnection(connectionString);
    }

    /// <inheritdoc/>
    protected override void ClearDriverPool(string connectionStringValue)
    {
        using var connection = new NpgsqlConnection(connectionStringValue);
        NpgsqlConnection.ClearPool(connection);
    }

    /// <inheritdoc/>
    /// <returns>A new <see cref="PostgresConnectionEnvelope"/>.</returns>
    protected override StorageConnectionEnvelopeBase<NpgsqlConnection> WrapConnection(NpgsqlConnection connection)
    {
        return new PostgresConnectionEnvelope(connection, InstanceType);
    }
}
