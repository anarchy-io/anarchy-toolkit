using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Core.Service.Host;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.Exceptions;
using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;

/// <summary>
///     Keeps opened connections of a single <see cref="DataStorageInstanceType" /> for reuse.
///     Providers only supply how a connection is created.
///     Disposing the pool closes every idle connection; connections released afterwards are closed instead of pooled.
/// </summary>
/// <typeparam name="TDbConnection">The type of database connection pooled.</typeparam>
/// <param name="instanceType">The instance type (reader or writer) the pool connects to.</param>
/// <param name="connectionString">Connection string used to create new connections.</param>
/// <param name="telemetry">Application telemetry used for metrics, if any.</param>
/// <param name="poolKey">
///     Service key the pool is registered under (<see cref="DbServiceKeys" />), recorded as the <c>pool</c> tag; the tag
///     is absent when <see langword="null" />.
/// </param>
/// <remarks>
///     <para>
///     Idle connections are kept in a thread-safe bag without an upper bound; a new connection is created whenever
///     the bag is empty. Connections returned closed are disposed instead of pooled. The pool does not limit the
///     number of concurrent connections itself (the ADO.NET provider's own pooling still applies).
///     </para>
///     <para>
///     <see cref="DestroyAsync" /> closes idle connections but keeps the pool usable, whereas <see cref="Dispose()" /> /
///     <see cref="DisposeAsync" /> also mark it disposed so that <see cref="ConnectAsync" /> throws. All of them remove
///     every idle connection even when disposing some fails, then throw a
///     <see cref="DbConnectionPoolDisposalException" /> with all the failures.
///     </para>
///     <para>
///     With telemetry, the pool counts <c>&lt;pool_class&gt;.connect_async.connect</c>, tagged <c>source</c>
///     (<c>pooled</c>, <c>reopened</c> or <c>new</c>) and <c>success</c>, and
///     <c>&lt;pool_class&gt;.release_async.release</c>, tagged <c>result</c> (<c>returned</c> or <c>disposed</c>).
///     </para>
/// </remarks>
/// <example>
///     <code language="csharp">
///     public sealed class MyConnectionPool(DataStorageInstanceType instanceType, string connectionString)
///         : DbConnectionPoolBase&lt;NpgsqlConnection&gt;(instanceType, connectionString)
///     {
///         protected override NpgsqlConnection CreateConnection(string connectionString) => new(connectionString);
///     }
///     </code>
/// </example>
public abstract class DbConnectionPoolBase<TDbConnection>(
    DataStorageInstanceType instanceType,
    string connectionString,
    AppTelemetry? telemetry,
    string? poolKey)
    : IDbConnectionPool<TDbConnection>, IProcessSnapshotParticipant, IDisposable, IAsyncDisposable
    where TDbConnection : DbConnection
{
    private readonly ConcurrentBag<TDbConnection> _pool = [];
    private volatile bool _isDisposed;

    /// <summary>Creates a pool that records no metrics.</summary>
    /// <param name="instanceType">The instance type (reader or writer) the pool connects to.</param>
    /// <param name="connectionString">Connection string used to create new connections.</param>
    protected DbConnectionPoolBase(DataStorageInstanceType instanceType, string connectionString)
        : this(instanceType, connectionString, null, null)
    {
    }

    /// <summary>The instance type (reader or writer) the pool connects to.</summary>
    protected DataStorageInstanceType InstanceType => instanceType;

    /// <summary>Creates a new, not yet opened, connection.</summary>
    /// <param name="connectionString">The connection string supplied to the pool.</param>
    /// <returns>The new connection.</returns>
    protected abstract TDbConnection CreateConnection(string connectionString);

    /// <summary>
    ///     Called every time a connection has been opened, before it is handed out. Providers use it to apply
    ///     session settings that cannot be expressed in the connection string.
    /// </summary>
    /// <remarks>When it throws, the pool disposes the connection and rethrows the exception.</remarks>
    /// <param name="connection">The connection just opened.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the session has been prepared.</returns>
    protected virtual Task OnOpenedAsync(TDbConnection connection, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    /// <remarks>
    ///     Reuses an idle connection when available (re-opening it, and calling <see cref="OnOpenedAsync" />, if it was
    ///     closed); otherwise creates and opens a new one. A connection that cannot be opened or prepared is disposed
    ///     and the exception propagates unchanged; if disposing fails too, that failure is available in the exception's
    ///     <see cref="Exception.Data" /> under <c>DbConnectionPool.DisposeFailure</c>.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the pool has been disposed.</exception>
    public async Task<StorageConnectionEnvelopeBase<TDbConnection>> ConnectAsync(
        CancellationToken? cancellationToken = null)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var caller = this.CalledFrom();
        var token = cancellationToken ?? CancellationToken.None;
        var source = "new";
        TDbConnection? connection = null;

        try
        {
            if (_pool.TryTake(out connection))
            {
                source = connection.State == ConnectionState.Open ? "pooled" : "reopened";
            }
            else
            {
                connection = CreateConnection(connectionString);
            }

            if (source != "pooled")
            {
                await connection.OpenAsync(token);
                await OnOpenedAsync(connection, token);
            }

            var envelope = WrapConnection(connection);
            CountConnect(caller, source, true);

            return envelope;
        }
        catch (Exception exception)
        {
            if (connection is not null)
            {
                await DisposeFailedConnectionAsync(connection, exception);
            }

            CountConnect(caller, source, false);
            throw;
        }
    }

    /// <inheritdoc />
    /// <remarks>Open connections are returned to the pool; closed ones, or any after disposal, are disposed.</remarks>
    public Task ReleaseAsync(StorageConnectionEnvelopeBase<TDbConnection> envelope,
                             CancellationToken? cancellationToken = null)
    {
        var caller = this.CalledFrom();

        if (!_isDisposed && envelope.DataStorageConnection.State == ConnectionState.Open)
        {
            _pool.Add(envelope.DataStorageConnection);
            CountRelease(caller, "returned");
        }
        else
        {
            try
            {
                envelope.DataStorageConnection.Dispose();
            }
            finally
            {
                CountRelease(caller, "disposed");
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>Disposes every idle connection. Connections currently handed out are not affected.</summary>
    /// <param name="cancellationToken">Not used.</param>
    /// <returns>A completed task.</returns>
    public Task DestroyAsync(CancellationToken? cancellationToken = null)
    {
        DisposePooledConnections();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    int IProcessSnapshotParticipant.Order => IProcessSnapshotParticipant.ResourceOrder;

    /// <summary>Disposes the idle connections and clears the driver's own pool, so none is frozen in the snapshot.</summary>
    /// <returns>A completed task.</returns>
    public Task BeforeSnapshotAsync()
    {
        ClearAll();
        return Task.CompletedTask;
    }

    /// <summary>Clears the same connections as <see cref="BeforeSnapshotAsync" />, which are dead after a restore.</summary>
    /// <returns>A completed task.</returns>
    public Task AfterRestoreAsync() => BeforeSnapshotAsync();

    /// <summary>
    ///     Clears the ADO.NET driver's own pool for this connection string, where disposed connections stay open. Does
    ///     nothing by default; providers override it.
    /// </summary>
    /// <param name="connectionString">The connection string supplied to the pool.</param>
    protected virtual void ClearDriverPool(string connectionString)
    {
    }

    private void ClearAll()
    {
        try
        {
            DisposePooledConnections();
        }
        finally
        {
            ClearDriverPool(connectionString);
        }
    }

    /// <summary>Marks the pool as disposed and disposes every idle connection.</summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the resources held by this instance.</summary>
    /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _isDisposed = true;
            DisposePooledConnections();
        }
    }

    /// <summary>Marks the pool as disposed and asynchronously disposes every idle connection.</summary>
    /// <returns>A task that completes when the idle connections have been disposed.</returns>
    public async ValueTask DisposeAsync()
    {
        _isDisposed = true;

        GC.SuppressFinalize(this);

        List<Exception> failures = [];
        while (_pool.TryTake(out var conn))
        {
            try
            {
                await conn.DisposeAsync();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        ThrowIfAny(failures);
    }

    private static async Task DisposeFailedConnectionAsync(TDbConnection connection, Exception failure)
    {
        try
        {
            await connection.DisposeAsync();
        }
        catch (Exception disposeFailure)
        {
            failure.Data["DbConnectionPool.DisposeFailure"] = disposeFailure;
        }
    }

    private void CountConnect(CallSite caller, string source, bool success)
    {
        telemetry?.IncrementCounter(caller, MetricSuffixes.Connect, 1,
            DbMetrics.WithPool(poolKey, new("source", source), new("success", success)));
    }

    private void CountRelease(CallSite caller, string result)
    {
        telemetry?.IncrementCounter(caller, MetricSuffixes.Release, 1,
            DbMetrics.WithPool(poolKey, new KeyValuePair<string, object?>("result", result)));
    }

    private void DisposePooledConnections()
    {
        List<Exception> failures = [];
        while (_pool.TryTake(out var conn))
        {
            try
            {
                conn.Dispose();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        ThrowIfAny(failures);
    }

    private static void ThrowIfAny(List<Exception> failures)
    {
        if (failures.Count > 0)
        {
            throw new DbConnectionPoolDisposalException(failures);
        }
    }

    /// <summary>Wraps an opened connection in the envelope handed to callers.</summary>
    /// <param name="connection">The opened connection.</param>
    /// <returns>By default a new <see cref="DbConnectionEnvelope{TDbConnection}" />.</returns>
    protected virtual StorageConnectionEnvelopeBase<TDbConnection> WrapConnection(TDbConnection connection)
    {
        return new DbConnectionEnvelope<TDbConnection>(connection, instanceType);
    }
}
