using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Configuration.Storage.Database;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Configuration.Storage.Database;

/// <summary>
///     Options that configure the Postgres resilience (retry) pipeline.
/// </summary>
/// <param name="RetryCount">Maximum number of retry attempts for transient failures.</param>
/// <remarks>
/// Consumed by <see cref="Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Service.Storage.Database.Postgres.PostgresAsyncRetryPolicyBuilder"/>;
/// the exceptions retried are those classified as transient by
/// <see cref="Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Service.Storage.Database.Postgres.PostgresDbDialect"/>.
/// </remarks>
public sealed record PostgresResilienceOptions(int RetryCount) : DbResilienceOptions(RetryCount)
{
    /// <summary>Extra PostgreSQL SQL states (for example <c>40001</c>, serialization failure) retried on top of the dialect's transient errors. Empty by default.</summary>
    public IReadOnlyCollection<string> AdditionalTransientSqlStates { get; init; } = [];
}
