using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.Exceptions;
using Anarchy.Toolkit.Testing.Db.Fake;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Persistence.Db.Service.Storage.Database;

public class DbConnectionPoolBaseTest
{
    private const string ConnectMetric = "dummy_connection_pool.connect_async.connect";
    private const string ReleaseMetric = "dummy_connection_pool.release_async.release";

    private sealed class DummyConnectionPool(AppTelemetry? telemetry = null, string? poolKey = null)
        : DbConnectionPoolBase<RecordingDbConnection>(DataStorageInstanceType.Reader, "Data Source=dummy", telemetry, poolKey)
    {
        public List<RecordingDbConnection> Created { get; } = [];

        public List<string> DriverPoolsCleared { get; } = [];

        public Exception? OpenFailure { get; set; }

        public Exception? OnOpenedFailure { get; set; }

        public Exception? DisposeFailure { get; set; }

        protected override RecordingDbConnection CreateConnection(string connectionString)
        {
            var connection = new RecordingDbConnection(connectionString)
            {
                OpenFailure = OpenFailure,
                DisposeFailure = DisposeFailure
            };
            Created.Add(connection);
            return connection;
        }

        protected override Task OnOpenedAsync(RecordingDbConnection connection, CancellationToken cancellationToken) =>
            OnOpenedFailure is null ? Task.CompletedTask : Task.FromException(OnOpenedFailure);

        protected override void ClearDriverPool(string connectionString) => DriverPoolsCleared.Add(connectionString);
    }

    [Theory]
    [InlineData("before")]
    [InlineData("after")]
    [InlineData("destroy")]
    [InlineData("dispose")]
    [InlineData("disposeAsync")]
    public async Task Clearing_WhenDisposalsFail_StillEmptiesThePoolAndReportsEveryFailure(string operation)
    {
        var pool = new DummyConnectionPool { DisposeFailure = new InvalidOperationException("broken") };
        var first = await pool.ConnectAsync();
        var second = await pool.ConnectAsync();
        await pool.ReleaseAsync(first);
        await pool.ReleaseAsync(second);

        Func<Task> act = operation switch
        {
            "before" => () => pool.BeforeSnapshotAsync(),
            "after" => () => pool.AfterRestoreAsync(),
            "destroy" => () => pool.DestroyAsync(),
            "dispose" => () => { pool.Dispose(); return Task.CompletedTask; }
            ,
            _ => async () => await pool.DisposeAsync()
        };

        var failure = (await act.Should().ThrowAsync<DbConnectionPoolDisposalException>()).Which;
        failure.FailedConnectionCount.Should().Be(2);
        failure.InnerExceptions.Should().OnlyContain(inner => ReferenceEquals(inner, pool.DisposeFailure));
        pool.Created.Should().OnlyContain(connection => connection.DisposeCount == 1);
        if (operation is "before" or "after")
        {
            pool.DriverPoolsCleared.Should().ContainSingle();
            (await pool.ConnectAsync()).DataStorageConnection.Should().BeSameAs(pool.Created[2]);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProcessSnapshot_ClearsIdleConnectionsAndTheDriverPool_AndKeepsThePoolUsable(bool before)
    {
        var pool = new DummyConnectionPool();
        await pool.ReleaseAsync(await pool.ConnectAsync());

        await (before ? pool.BeforeSnapshotAsync() : pool.AfterRestoreAsync());

        pool.Created[0].DisposeCount.Should().Be(1);
        pool.DriverPoolsCleared.Should().Equal("Data Source=dummy");
        (await pool.ConnectAsync()).DataStorageConnection.Should().BeSameAs(pool.Created[1]);
    }

    [Fact]
    public async Task ConnectAsync_WhenPoolIsEmpty_CreatesAndOpensConnection()
    {
        var pool = new DummyConnectionPool();

        var envelope = await pool.ConnectAsync();

        pool.Created.Should().ContainSingle();
        envelope.DataStorageConnection.Should().BeSameAs(pool.Created[0]);
        envelope.DataStorageConnection.ConnectionString.Should().Be("Data Source=dummy");
        envelope.DataStorageConnection.OpenCount.Should().Be(1);
        envelope.InstanceType.Should().Be(DataStorageInstanceType.Reader);
        envelope.ConnectionId.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ConnectAsync_AfterReleasingOpenConnection_ReusesIt()
    {
        var pool = new DummyConnectionPool();
        var first = await pool.ConnectAsync();
        await pool.ReleaseAsync(first);

        var second = await pool.ConnectAsync();

        pool.Created.Should().ContainSingle();
        second.DataStorageConnection.Should().BeSameAs(first.DataStorageConnection);
        second.ConnectionId.Should().NotBe(first.ConnectionId);
    }

    [Fact]
    public async Task ReleaseAsync_WhenConnectionIsClosed_DisposesInsteadOfPooling()
    {
        var pool = new DummyConnectionPool();
        var first = await pool.ConnectAsync();
        await first.DataStorageConnection.CloseAsync();

        await pool.ReleaseAsync(first);
        var second = await pool.ConnectAsync();

        first.DataStorageConnection.IsDisposed.Should().BeTrue();
        second.DataStorageConnection.Should().NotBeSameAs(first.DataStorageConnection);
        pool.Created.Should().HaveCount(2);
    }

    [Fact]
    public async Task DestroyAsync_DisposesPooledConnections()
    {
        var pool = new DummyConnectionPool();
        var envelope = await pool.ConnectAsync();
        await pool.ReleaseAsync(envelope);

        await pool.DestroyAsync();

        envelope.DataStorageConnection.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task DisposeAsync_DisposesPooledConnections()
    {
        var pool = new DummyConnectionPool();
        var envelope = await pool.ConnectAsync();
        await pool.ReleaseAsync(envelope);

        await pool.DisposeAsync();

        envelope.DataStorageConnection.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task Dispose_DisposesPooledConnections()
    {
        var pool = new DummyConnectionPool();
        var envelope = await pool.ConnectAsync();
        await pool.ReleaseAsync(envelope);

        pool.Dispose();

        envelope.DataStorageConnection.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task ReleaseAsync_AfterDispose_DisposesInsteadOfPooling()
    {
        var pool = new DummyConnectionPool();
        var envelope = await pool.ConnectAsync();

        await pool.DisposeAsync();
        await pool.ReleaseAsync(envelope);

        envelope.DataStorageConnection.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task ConnectAsync_AfterDispose_Throws()
    {
        var pool = new DummyConnectionPool();

        await pool.DisposeAsync();

        var connect = () => pool.ConnectAsync();
        await connect.Should().ThrowAsync<ObjectDisposedException>();
    }

    [Fact]
    public async Task ConnectAsync_WhenOpeningANewConnectionFails_DisposesItAndStaysUsable()
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new InvalidOperationException("open failed");
        var pool = new DummyConnectionPool { OpenFailure = failure };

        var connect = () => pool.ConnectAsync(token);

        (await connect.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        pool.Created.Should().ContainSingle().Which.DisposeCount.Should().Be(1);

        pool.OpenFailure = null;
        var envelope = await pool.ConnectAsync(token);
        envelope.DataStorageConnection.Should().BeSameAs(pool.Created[1]);
    }

    [Fact]
    public async Task ConnectAsync_WhenReopeningAnIdleConnectionFails_DisposesItAndStaysUsable()
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new InvalidOperationException("reopen failed");
        var pool = new DummyConnectionPool();
        var idle = await AddClosedIdleConnectionAsync(pool, token);
        idle.OpenFailure = failure;

        var connect = () => pool.ConnectAsync(token);

        (await connect.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        idle.DisposeCount.Should().Be(1);

        var envelope = await pool.ConnectAsync(token);
        envelope.DataStorageConnection.Should().NotBeSameAs(idle);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConnectAsync_WhenPreparingTheSessionFails_DisposesTheConnection(bool reopen)
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new InvalidOperationException("session failed");
        var pool = new DummyConnectionPool();
        if (reopen)
        {
            await AddClosedIdleConnectionAsync(pool, token);
        }

        pool.OnOpenedFailure = failure;
        var connect = () => pool.ConnectAsync(token);

        (await connect.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        pool.Created.Should().ContainSingle().Which.DisposeCount.Should().Be(1);

        pool.OnOpenedFailure = null;
        await pool.ConnectAsync(token);
        pool.Created.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConnectAsync_WhenCancelled_DisposesTheConnection(bool reopen)
    {
        var pool = new DummyConnectionPool();
        if (reopen)
        {
            await AddClosedIdleConnectionAsync(pool, TestContext.Current.CancellationToken);
        }

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var connect = () => pool.ConnectAsync(cancellation.Token);

        await connect.Should().ThrowAsync<OperationCanceledException>();
        pool.Created.Should().ContainSingle().Which.DisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ConnectAsync_WhenDisposingTheFailedConnectionFailsToo_KeepsTheOriginalException()
    {
        var failure = new InvalidOperationException("open failed");
        var disposeFailure = new InvalidOperationException("dispose failed");
        var pool = new DummyConnectionPool { OpenFailure = failure, DisposeFailure = disposeFailure };

        var connect = () => pool.ConnectAsync(TestContext.Current.CancellationToken);

        var thrown = (await connect.Should().ThrowAsync<InvalidOperationException>()).Which;
        thrown.Should().BeSameAs(failure);
        thrown.Data["DbConnectionPool.DisposeFailure"].Should().BeSameAs(disposeFailure);
        pool.Created.Should().ContainSingle().Which.DisposeCount.Should().Be(1);
    }

    [Theory]
    [InlineData(DbServiceKeys.Writer)]
    [InlineData(DbServiceKeys.Reader)]
    public async Task Metrics_CountEachSourceAndResultWithThePoolKey(string key)
    {
        var token = TestContext.Current.CancellationToken;
        using var capture = new TestTelemetry();
        var pool = new DummyConnectionPool(capture.Telemetry, key);

        var created = await pool.ConnectAsync(token);
        await pool.ReleaseAsync(created, token);
        var pooled = await pool.ConnectAsync(token);
        await pool.ReleaseAsync(pooled, token);
        await pooled.DataStorageConnection.CloseAsync();
        var reopened = await pool.ConnectAsync(token);
        await reopened.DataStorageConnection.CloseAsync();
        await pool.ReleaseAsync(reopened, token);

        capture.Metrics.Named(ConnectMetric).Select(metric => metric.Tags["source"]).Should().Equal("new", "pooled", "reopened");
        capture.Metrics.Series(ConnectMetric, new("pool", key), new("success", true)).Should().HaveCount(3);
        capture.Metrics.Named(ReleaseMetric).Select(metric => metric.Tags["result"])
            .Should().Equal("returned", "returned", "disposed");
        capture.Metrics.Series(ReleaseMetric, new KeyValuePair<string, object?>("pool", key)).Should().HaveCount(3);
    }

    [Fact]
    public async Task Metrics_WithoutAPoolKey_OmitThePoolTag()
    {
        var token = TestContext.Current.CancellationToken;
        using var capture = new TestTelemetry();
        var pool = new DummyConnectionPool(capture.Telemetry);

        await pool.ReleaseAsync(await pool.ConnectAsync(token), token);

        capture.Metrics.Metrics.Should().HaveCount(2).And.OnlyContain(metric => !metric.Tags.ContainsKey("pool"));
    }

    [Fact]
    public async Task Metrics_WhenConnectingFails_CountTheAttemptedSource()
    {
        var token = TestContext.Current.CancellationToken;
        using var capture = new TestTelemetry();
        var pool = new DummyConnectionPool(capture.Telemetry);
        var idle = await AddClosedIdleConnectionAsync(pool, token);
        idle.OpenFailure = new InvalidOperationException("reopen failed");
        pool.OpenFailure = new InvalidOperationException("open failed");

        var connect = () => pool.ConnectAsync(token);
        await connect.Should().ThrowAsync<InvalidOperationException>();
        await connect.Should().ThrowAsync<InvalidOperationException>();

        capture.Metrics.Series(ConnectMetric, new KeyValuePair<string, object?>("success", false))
            .Select(metric => metric.Tags["source"]).Should().Equal("reopened", "new");
    }

    private static async Task<RecordingDbConnection> AddClosedIdleConnectionAsync(DummyConnectionPool pool,
                                                                                  CancellationToken token)
    {
        var envelope = await pool.ConnectAsync(token);
        await pool.ReleaseAsync(envelope, token);
        await envelope.DataStorageConnection.CloseAsync();
        return envelope.DataStorageConnection;
    }
}
