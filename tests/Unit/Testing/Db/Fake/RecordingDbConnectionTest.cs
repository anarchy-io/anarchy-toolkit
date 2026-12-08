using Anarchy.Toolkit.Testing.Db.Fake;
using AwesomeAssertions;
using System.Data;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Db.Fake;

public sealed class RecordingDbConnectionTest
{
    [Fact]
    public void OpenAndBeginTransaction_RecordLifecycleWithoutExecutingCommands()
    {
        var connection = new RecordingDbConnection("test-connection");

        connection.Open();
        var transaction = connection.BeginTransaction();
        transaction.Commit();
        transaction.Dispose();
        connection.Close();

        connection.State.Should().Be(ConnectionState.Closed);
        connection.OpenCount.Should().Be(1);
        connection.Transactions.Should().ContainSingle().Which.Should().Match<RecordingDbTransaction>(recorded =>
            recorded.IsCommitted && recorded.IsDisposed && recorded.RollbackCount == 0);
        var createCommand = () => connection.CreateCommand();
        createCommand.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void FailureInjection_RecordsAttemptsAndStateBeforePropagating()
    {
        var connection = new RecordingDbConnection("test-connection");
        connection.Open();
        var transaction = (RecordingDbTransaction)connection.BeginTransaction();
        var failure = new InvalidOperationException("rollback failed");
        connection.RollbackFailure = failure;

        var rollback = () => transaction.Rollback();

        rollback.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        transaction.RollbackCount.Should().Be(1);
        transaction.IsRolledBack.Should().BeFalse();
    }
}
