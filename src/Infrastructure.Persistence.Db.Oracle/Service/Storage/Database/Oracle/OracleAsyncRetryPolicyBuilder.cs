using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Oracle.ManagedDataAccess.Client;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle.Service.Storage.Database.Oracle;

/// <summary>
/// Oracle flavour of <see cref="Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.DbAsyncRetryPolicyBuilder{TDbConnection, TDialect}"/>:
/// builds the exponential back-off retry pipeline for exceptions that <see cref="OracleDbDialect"/> classifies as transient.
/// </summary>
/// <remarks>Registered as a singleton by <c>ModuleOracle</c>.</remarks>
/// <param name="options">Resilience options; <c>RetryCount</c> sets the maximum number of retries.</param>
/// <param name="telemetry">Application telemetry used to log a warning on every retry and to count retries.</param>
public class OracleAsyncRetryPolicyBuilder(OracleResilienceOptions options, AppTelemetry? telemetry = null)
    : DbAsyncRetryPolicyBuilder<OracleConnection, OracleDbDialect>(options, telemetry)
{
    private readonly IReadOnlyCollection<int> _additionalTransientErrorNumbers = options.AdditionalTransientErrorNumbers;

    /// <inheritdoc/>
    /// <remarks>Also retries a <see cref="OracleException"/> whose <c>Number</c> is listed in <c>AdditionalTransientErrorNumbers</c>.</remarks>
    protected override bool IsTransient(Exception exception) =>
        base.IsTransient(exception)
        || (exception is OracleException providerException && _additionalTransientErrorNumbers.Contains(providerException.Number));
}
