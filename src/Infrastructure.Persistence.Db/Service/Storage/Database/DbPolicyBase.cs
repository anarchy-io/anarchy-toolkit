using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.Exceptions;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;

/// <summary>
///     Generic abstract implementation of a database policy to handle database operations.
///     The operation will be executed in a provided callback function.
///     On execute it will retrieve a new connection from the pool. When used in combination with a unit of work session,
///     the active connection will be retrieved from the <c>IAsyncFlowContext</c>.
/// </summary>
/// <typeparam name="TDbConnection">The type of database connection.</typeparam>
/// <remarks>
///     Connections acquired from the pool are released after the callback; connections taken from an active unit of
///     work session are left to the session. Every execution, including one whose connection cannot be acquired, records
///     <c>&lt;policy_class&gt;.execute_async.execution_time</c> (seconds) through application telemetry, tagged
///     <c>success</c> and <c>operation_name</c>.
/// </remarks>
public abstract class DbPolicyBase<TDbConnection> : IStoragePolicy<TDbConnection>
    where TDbConnection : DbConnection
{
    /// <summary>
    ///     <c>IAsyncFlowContext</c> that contains active database connections within a unit of work session
    /// </summary>
    protected readonly IAsyncFlowContext<StorageConnectionEnvelopeBase<TDbConnection>> ActiveConnectionContext;

    /// <summary>
    ///     Connection pool of the database
    /// </summary>
    protected readonly IDbConnectionPool<TDbConnection> DbConnectionPool;

    /// <summary>
    ///     Application telemetry used for logging and metrics
    /// </summary>
    protected readonly AppTelemetry? Telemetry;

    /// <summary>
    ///     Initializes the policy.
    /// </summary>
    /// <param name="dbConnectionPool">Connection pool of the database</param>
    /// <param name="asyncFlowContext">
    ///     <c>IAsyncFlowContext</c> that contains active database connections within a unit of work
    ///     session
    /// </param>
    /// <param name="telemetry">Application telemetry facade.</param>
    protected DbPolicyBase(
        IDbConnectionPool<TDbConnection> dbConnectionPool,
        IAsyncFlowContext<StorageConnectionEnvelopeBase<TDbConnection>> asyncFlowContext,
        AppTelemetry? telemetry = null
    )
    {
        DbConnectionPool = dbConnectionPool;
        ActiveConnectionContext = asyncFlowContext;
        Telemetry = telemetry;
    }

    /// <summary>
    ///     Execute a database operation in a custom function provided by the user. The callback function will return
    ///     the active connection where database operation can be executed on.
    ///     When used in combination with a unit of work the active connection will be retrieved from the
    ///     <c>IAsyncFlowContext</c> else a new connection will be retrieved from the connection pool.
    /// </summary>
    /// <param name="callback">The callback function that is provided by the user that will be executed</param>
    /// <param name="operationName">
    ///     Name of the operation, recorded as the <c>operation_name</c> tag. When omitted on a call made through this
    ///     class, the compiler passes the calling member's name.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <typeparam name="TDbResult">Type of the callback result.</typeparam>
    /// <exception cref="DbConnectionAcquisitionException">Thrown when a connection cannot be acquired from the pool.</exception>
    /// <exception cref="DbConnectionReleaseException">Thrown when the connection cannot be released back to the pool.</exception>
    /// <returns>Database result mapped to the provided type</returns>
    /// <remarks>
    ///     <para>Exceptions raised by <paramref name="callback" /> propagate unchanged.</para>
    ///     <para>
    ///     Every call records the histogram <c>&lt;policy_class&gt;.execute_async.execution_time</c> (seconds, measured
    ///     from before the connection is acquired), tagged <c>success</c> and, when known, <c>operation_name</c>.
    ///     A failure to acquire a connection is recorded with <c>success=false</c>.
    ///     </para>
    /// </remarks>
    public async Task<TDbResult> ExecuteAsync<TDbResult>(
        StoragePolicyCallback<TDbConnection, TDbResult> callback,
        [CallerMemberName] string? operationName = null,
        CancellationToken? cancellationToken = null
    )
    {
        var timer = Stopwatch.StartNew();
        var caller = this.CalledFrom();
        var releaseConnection = false;
        var success = false;
        StorageConnectionEnvelopeBase<TDbConnection>? connection = null;

        try
        {
            if (ActiveConnectionContext.TryGetValue(out var activeConnection))
            {
                connection = activeConnection;
                Telemetry?.Log(LogLevel.Debug, caller, null, "Retrieved active connection from async flow context");
            }
            else
            {
                // No active connection in scope so retrieve a new connection from the pool
                try
                {
                    connection = await DbConnectionPool.ConnectAsync(cancellationToken);
                    releaseConnection = true;
                    Telemetry?.Log(LogLevel.Debug, caller, null, "Retrieved new connection from the pool");
                }
                catch (Exception exception)
                {
                    throw new DbConnectionAcquisitionException(exception);
                }
            }

            // Execute the callback function and pass the connection
            var result = await ExecuteCallbackAsync(callback, connection!, cancellationToken);

            Telemetry?.Log(LogLevel.Debug, caller, null, "Finished policy execution");
            success = true;

            return result;
        }
        finally
        {
            KeyValuePair<string, object?>[] tags = [new("success", success)];
            if (!string.IsNullOrEmpty(operationName))
            {
                tags = [.. tags, new("operation_name", operationName)];
            }

            Telemetry?.RecordDuration(caller, timer.Elapsed, tags);

            if (connection is not null)
            {
                await CleanupAsync(releaseConnection, connection, cancellationToken);

                if (releaseConnection)
                {
                    Telemetry?.Log(LogLevel.Debug, caller, null, "Connection released to the pool");
                }
            }
        }
    }

    /// <summary>Internal execute callback that can be overridden to execute the callback function in a different way</summary>
    /// <param name="callback">The callback function that is provided by the user that will be executed</param>
    /// <param name="connection">The active database connection that can be used to execute a database operation</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <typeparam name="TDbResult">Type of the callback result.</typeparam>
    /// <returns>Database result mapped to the provided type</returns>
    protected abstract Task<TDbResult> ExecuteCallbackAsync<TDbResult>(
        StoragePolicyCallback<TDbConnection, TDbResult> callback,
        StorageConnectionEnvelopeBase<TDbConnection> connection,
        CancellationToken? cancellationToken = null
    );

    /// <summary>
    ///     Cleanup the connection
    /// </summary>
    /// <exception cref="DbPolicyExecutionException">Throws when unable to release the connection back to the pool</exception>
    private async Task CleanupAsync(bool releaseConnection, StorageConnectionEnvelopeBase<TDbConnection> storage,
                                    CancellationToken? cancellationToken = null)
    {
        if (!releaseConnection)
        {
            return;
        }

        try
        {
            await DbConnectionPool.ReleaseAsync(storage, cancellationToken);
        }
        catch (Exception exception)
        {
            throw new DbConnectionReleaseException(exception);
        }
    }
}
