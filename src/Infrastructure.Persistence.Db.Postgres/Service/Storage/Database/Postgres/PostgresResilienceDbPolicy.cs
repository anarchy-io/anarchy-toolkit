using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Npgsql;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Service.Storage.Database.Postgres;

/// <summary>
/// PostgreSQL flavour of <see cref="Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.ResilienceDbPolicy{TDbConnection}"/>: executes database
/// callbacks with retries, using the active unit-of-work connection when present or a pooled one otherwise.
/// </summary>
/// <remarks>
/// <c>ModulePostgres</c> registers one instance per instance type, keyed <c>"writer"</c> and <c>"reader"</c>, as
/// <c>IStoragePolicy&lt;NpgsqlConnection&gt;</c>; the unkeyed registration resolves to the writer.
/// </remarks>
/// <param name="retryPolicyBuilder">Builder of the retry pipeline.</param>
/// <param name="dbConnectionPool">Connection pool used when no unit of work session is active.</param>
/// <param name="asyncFlowContext">Async flow context holding the connection of the active unit of work session, if any.</param>
/// <param name="telemetry">Optional application telemetry used for logging and metrics.</param>
/// <param name="poolKey">Service key the policy is registered under, recorded as the <c>pool</c> metric tag, if any.</param>
public class PostgresResilienceDbPolicy(
    IAsyncRetryPolicyBuilder<NpgsqlConnection> retryPolicyBuilder,
    IDbConnectionPool<NpgsqlConnection> dbConnectionPool,
    IAsyncFlowContext<StorageConnectionEnvelopeBase<NpgsqlConnection>> asyncFlowContext,
    AppTelemetry? telemetry,
    string? poolKey)
    : ResilienceDbPolicy<NpgsqlConnection>(retryPolicyBuilder, dbConnectionPool, asyncFlowContext, telemetry, poolKey)
{
    /// <summary>Creates a policy without a pool key.</summary>
    /// <param name="retryPolicyBuilder">Builder of the retry pipeline.</param>
    /// <param name="dbConnectionPool">Connection pool used when no unit of work session is active.</param>
    /// <param name="asyncFlowContext">Async flow context holding the connection of the active unit of work session, if any.</param>
    /// <param name="telemetry">Optional application telemetry used for logging and metrics.</param>
    public PostgresResilienceDbPolicy(
        IAsyncRetryPolicyBuilder<NpgsqlConnection> retryPolicyBuilder,
        IDbConnectionPool<NpgsqlConnection> dbConnectionPool,
        IAsyncFlowContext<StorageConnectionEnvelopeBase<NpgsqlConnection>> asyncFlowContext,
        AppTelemetry? telemetry = null)
        : this(retryPolicyBuilder, dbConnectionPool, asyncFlowContext, telemetry, null)
    {
    }
}
