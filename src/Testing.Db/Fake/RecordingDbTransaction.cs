using System.Data;
using System.Data.Common;

namespace Anarchy.Toolkit.Testing.Db.Fake;

/// <summary>
/// An in-memory <see cref="DbTransaction"/> that records commit, rollback and disposal calls.
/// </summary>
/// <remarks>
/// This double only records lifecycle operations; it does not provide transactional atomicity, rollback, isolation or
/// concurrency guarantees. Failures are injected through its owning <see cref="RecordingDbConnection"/>.
/// </remarks>
public sealed class RecordingDbTransaction : DbTransaction
{
    private readonly RecordingDbConnection _connection;

    internal RecordingDbTransaction(RecordingDbConnection connection)
    {
        _connection = connection;
    }

    /// <summary>Whether <see cref="Commit"/> completed without an injected failure.</summary>
    public bool IsCommitted { get; private set; }

    /// <summary>Whether at least one <see cref="Rollback"/> completed without an injected failure.</summary>
    public bool IsRolledBack { get; private set; }

    /// <summary>Whether <see cref="Dispose(bool)"/> has been called.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>The number of rollback attempts, including attempts that threw an injected failure.</summary>
    public int RollbackCount { get; private set; }

    /// <inheritdoc/>
    public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;

    /// <inheritdoc/>
    protected override DbConnection DbConnection => _connection;

    /// <inheritdoc/>
    public override void Commit()
    {
        if (_connection.CommitFailure is not null)
        {
            throw _connection.CommitFailure;
        }

        IsCommitted = true;
    }

    /// <inheritdoc/>
    public override void Rollback()
    {
        RollbackCount++;
        if (_connection.RollbackFailure is not null)
        {
            throw _connection.RollbackFailure;
        }

        IsRolledBack = true;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        if (disposing && _connection.TransactionDisposeFailure is not null)
        {
            throw _connection.TransactionDisposeFailure;
        }

        base.Dispose(disposing);
    }
}
