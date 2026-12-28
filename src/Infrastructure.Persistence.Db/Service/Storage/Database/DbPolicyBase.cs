using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.Exceptions;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using CallSite = Anarchy.Toolkit.Core.Telemetry.CallSite;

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
///     <c>success</c> and <c>operation_name</c>. When the callback ran, its own duration is recorded too, as
///     <c>&lt;policy_class&gt;.execute_async.query_time</c>.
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
    ///     Service key the policy is registered under, recorded as the <c>pool</c> metric tag; <see langword="null" />
    ///     for a policy created without a key.
    /// </summary>
    protected string? PoolKey { get; }

    /// <summary>
    ///     Initializes the policy without a pool key.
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
        : this(dbConnectionPool, asyncFlowContext, telemetry, null)
    {
    }

    /// <summary>
    ///     Initializes the policy.
    /// </summary>
    /// <param name="dbConnectionPool">Connection pool of the database</param>
    /// <param name="asyncFlowContext">
    ///     <c>IAsyncFlowContext</c> that contains active database connections within a unit of work
    ///     session
    /// </param>
    /// <param name="telemetry">Application telemetry facade.</param>
    /// <param name="poolKey">Service key the policy is registered under (<see cref="DbServiceKeys" />), if any.</param>
    protected DbPolicyBase(
        IDbConnectionPool<TDbConnection> dbConnectionPool,
        IAsyncFlowContext<StorageConnectionEnvelopeBase<TDbConnection>> asyncFlowContext,
        AppTelemetry? telemetry,
        string? poolKey
    )
    {
        DbConnectionPool = dbConnectionPool;
        ActiveConnectionContext = asyncFlowContext;
        Telemetry = telemetry;
        PoolKey = poolKey;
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
    /// <exception cref="DbConnectionReleaseException">Thrown when release fails after a successful operation.</exception>
    /// <returns>Database result mapped to the provided type</returns>
    /// <remarks>
    ///     <para>Exceptions raised by <paramref name="callback" /> propagate unchanged. If release also fails, the
    ///     <see cref="DbConnectionReleaseException" /> is available in the original exception's
    ///     <see cref="Exception.Data" /> under <c>DbPolicy.CleanupFailure</c>.</para>
    ///     <para>
    ///     Every call records the histogram <c>&lt;policy_class&gt;.execute_async.execution_time</c> (seconds, measured
    ///     from before the connection is acquired), tagged <c>success</c> and, when known, <c>operation_name</c>.
    ///     A failure to acquire a connection is recorded with <c>success=false</c>.
    ///     </para>
    ///     <para>
    ///     When <paramref name="callback" /> ran, the histogram <c>&lt;policy_class&gt;.execute_async.query_time</c>
    ///     records the time spent in it, with the same tags plus <c>pool</c> when the policy has a key. It excludes
    ///     acquiring and releasing the connection and the delays between retries; the attempts of one call are added up.
    ///     </para>
    ///     <para>The connection is released before any metric is recorded.</para>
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
        TimeSpan? queryTime = null;
        Exception? operationFailure = null;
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
            var result = await ExecuteCallbackAsync<TDbResult>(MeasuredCallbackAsync, connection!, cancellationToken);

            Telemetry?.Log(LogLevel.Debug, caller, null, "Finished policy execution");
            success = true;

            return result;
        }
        catch (Exception exception)
        {
            operationFailure = exception;
            throw;
        }
        finally
        {
            var elapsed = timer.Elapsed;

            try
            {
                if (connection is not null)
                {
                    await CleanupAsync(releaseConnection, connection, cancellationToken);

                    if (releaseConnection)
                    {
                        Telemetry?.Log(LogLevel.Debug, caller, null, "Connection released to the pool");
                    }
                }
            }
            catch (DbConnectionReleaseException cleanupFailure) when (operationFailure is not null)
            {
                operationFailure.Data["DbPolicy.CleanupFailure"] = cleanupFailure;
            }
            finally
            {
                RecordDurations(caller, elapsed, queryTime, success, operationName);
            }
        }

        async Task<TDbResult> MeasuredCallbackAsync(StorageConnectionEnvelopeBase<TDbConnection> envelope,
                                                    CancellationToken? token)
        {
            var started = Stopwatch.GetTimestamp();
            try
            {
                return await callback(envelope, token);
            }
            finally
            {
                queryTime = (queryTime ?? TimeSpan.Zero) + Stopwatch.GetElapsedTime(started);
            }
        }
    }

    private void RecordDurations(CallSite caller, TimeSpan elapsed, TimeSpan? queryTime, bool success,
                                 string? operationName)
    {
        KeyValuePair<string, object?>[] tags = [new("success", success)];
        if (!string.IsNullOrEmpty(operationName))
        {
            tags = [.. tags, new("operation_name", operationName)];
        }

        Telemetry?.RecordDuration(caller, elapsed, tags);

        if (queryTime is not null)
        {
            Telemetry?.RecordDuration(AppTelemetry.MetricName(caller, MetricSuffixes.QueryTime), queryTime.Value,
                DbMetrics.WithPool(PoolKey, tags));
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
