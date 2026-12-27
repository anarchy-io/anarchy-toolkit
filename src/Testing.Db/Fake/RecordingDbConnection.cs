using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace Anarchy.Toolkit.Testing.Db.Fake;

/// <summary>
/// A provider-neutral in-memory <see cref="DbConnection"/> that records connection lifecycle and transaction creation.
/// </summary>
/// <remarks>
/// This double does not execute SQL, create commands or model database isolation, atomicity or concurrency. It is intended
/// for unit tests of code that coordinates ADO.NET connection and transaction lifecycles. Configured failures are thrown
/// at the corresponding operation; they do not represent provider-specific failure semantics.
/// </remarks>
public sealed class RecordingDbConnection : DbConnection
{
    private readonly List<RecordingDbTransaction> _transactions = [];
    private ConnectionState _state = ConnectionState.Closed;

    /// <summary>
    /// Creates a connection double with the supplied connection string.
    /// </summary>
    /// <param name="connectionString">A descriptive test connection string; no connection is opened.</param>
    public RecordingDbConnection(string connectionString)
    {
        ConnectionString = connectionString;
    }

    /// <summary>Whether <see cref="Dispose(bool)"/> has been called.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>The number of successful calls to <see cref="Open"/>.</summary>
    public int OpenCount { get; private set; }

    /// <summary>The number of dispose attempts, including attempts that threw an injected failure.</summary>
    public int DisposeCount { get; private set; }

    /// <summary>An injected failure thrown by each open attempt while this property is non-null.</summary>
    public Exception? OpenFailure { get; set; }

    /// <summary>An optional failure thrown by <see cref="BeginDbTransaction(IsolationLevel)"/> before a transaction is created.</summary>
    public Exception? BeginFailure { get; set; }

    /// <summary>An injected failure thrown by each commit attempt while this property is non-null.</summary>
    public Exception? CommitFailure { get; set; }

    /// <summary>An injected failure thrown by each rollback attempt while this property is non-null.</summary>
    public Exception? RollbackFailure { get; set; }

    /// <summary>An injected failure thrown by each transaction dispose attempt while this property is non-null.</summary>
    public Exception? TransactionDisposeFailure { get; set; }

    /// <summary>An injected failure thrown by each connection dispose attempt while this property is non-null.</summary>
    public Exception? DisposeFailure { get; set; }

    /// <inheritdoc/>
    [AllowNull]
    public override string ConnectionString { get; set; }

    /// <inheritdoc/>
    public override string Database => "test";

    /// <inheritdoc/>
    public override string DataSource => "test";

    /// <inheritdoc/>
    public override string ServerVersion => "1.0";

    /// <inheritdoc/>
    public override ConnectionState State => _state;

    /// <summary>The transactions begun by this connection, in creation order.</summary>
    public IReadOnlyList<RecordingDbTransaction> Transactions => _transactions.AsReadOnly();

    /// <inheritdoc/>
    public override void Open()
    {
        if (OpenFailure is not null)
        {
            throw OpenFailure;
        }

        _state = ConnectionState.Open;
        OpenCount++;
    }

    /// <inheritdoc/>
    public override void Close() => _state = ConnectionState.Closed;

    /// <inheritdoc/>
    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException(
        "RecordingDbConnection does not support database switching.");

    /// <inheritdoc/>
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        if (BeginFailure is not null)
        {
            throw BeginFailure;
        }

        var transaction = new RecordingDbTransaction(this);
        _transactions.Add(transaction);
        return transaction;
    }

    /// <inheritdoc/>
    protected override DbCommand CreateDbCommand() => throw new NotSupportedException(
        "RecordingDbConnection does not execute commands or SQL.");

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        _state = ConnectionState.Closed;
        IsDisposed = true;
        if (disposing)
        {
            DisposeCount++;
        }

        if (disposing && DisposeFailure is not null)
        {
            throw DisposeFailure;
        }

        base.Dispose(disposing);
    }
}
