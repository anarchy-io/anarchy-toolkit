using System.Data;
using System.Data.Common;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Persistence.Db.Dummy;

/// <summary>
/// In-memory <see cref="DbTransaction"/> that only tracks its committed/rolled back/disposed state.
/// </summary>
public sealed class DummyDbTransaction(DummyDbConnection connection) : DbTransaction
{
    public bool IsCommitted { get; private set; }

    public bool IsRolledBack { get; private set; }

    public bool IsDisposed { get; private set; }

    public int RollbackCount { get; private set; }

    public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
    protected override DbConnection DbConnection => connection;

    public override void Commit()
    {
        if (connection.CommitFailure is not null)
        {
            throw connection.CommitFailure;
        }

        IsCommitted = true;
    }

    public override void Rollback()
    {
        RollbackCount++;
        if (connection.RollbackFailure is not null)
        {
            throw connection.RollbackFailure;
        }

        IsRolledBack = true;
    }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        if (disposing && connection.TransactionDisposeFailure is not null)
        {
            throw connection.TransactionDisposeFailure;
        }

        base.Dispose(disposing);
    }
}
