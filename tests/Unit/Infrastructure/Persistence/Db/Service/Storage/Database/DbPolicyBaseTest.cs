using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.Exceptions;
using Anarchy.Toolkit.Testing.Db.Fake;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Persistence.Db.Service.Storage.Database;

public class DbPolicyBaseTest
{
    private sealed class DummyConnectionPool() : DbConnectionPoolBase<RecordingDbConnection>(DataStorageInstanceType.Reader, "Data Source=dummy")
    {
        protected override RecordingDbConnection CreateConnection(string connectionString) => new(connectionString);
    }

    private sealed class FailingConnectionPool() : DbConnectionPoolBase<RecordingDbConnection>(DataStorageInstanceType.Reader, "Data Source=dummy")
    {
        protected override RecordingDbConnection CreateConnection(string connectionString) =>
            throw new InvalidOperationException("no connection");
    }

    private static DbPolicy<RecordingDbConnection> Sut(TestTelemetry capture, DbConnectionPoolBase<RecordingDbConnection>? pool = null) =>
        new(pool ?? new DummyConnectionPool(),
            new AsyncLocalFlowContext<StorageConnectionEnvelopeBase<RecordingDbConnection>>(),
            capture.Telemetry);

    private const string MetricSuffix = ".execute_async.execution_time";
    private const string QueryTimeSuffix = ".execute_async.query_time";

    private sealed class CountingConnectionPool(TimeSpan connectDelay = default) : IDbConnectionPool<RecordingDbConnection>
    {
        public int ReleaseCount { get; private set; }
        public Exception? ReleaseFailure { get; init; }

        public async Task<StorageConnectionEnvelopeBase<RecordingDbConnection>> ConnectAsync(
            CancellationToken? cancellationToken = null)
        {
            await Task.Delay(connectDelay, cancellationToken ?? CancellationToken.None);
            return new DbConnectionEnvelope<RecordingDbConnection>(new RecordingDbConnection("Data Source=dummy"),
                DataStorageInstanceType.Reader);
        }

        public Task ReleaseAsync(StorageConnectionEnvelopeBase<RecordingDbConnection> connection,
                                 CancellationToken? cancellationToken = null)
        {
            ReleaseCount++;
            return ReleaseFailure is null ? Task.CompletedTask : Task.FromException(ReleaseFailure);
        }

        public Task DestroyAsync(CancellationToken? cancellationToken = null) => Task.CompletedTask;
    }

    private static DbPolicy<RecordingDbConnection> Sut(IDbConnectionPool<RecordingDbConnection> pool, AppTelemetry telemetry,
                                                       string? poolKey = null) =>
        new(pool, new AsyncLocalFlowContext<StorageConnectionEnvelopeBase<RecordingDbConnection>>(), telemetry, poolKey);

    [Fact]
    public async Task ExecuteAsync_EmitsLogsAndMetricsThroughTheInjectedTelemetry()
    {
        var token = TestContext.Current.CancellationToken;
        using var capture = new TestTelemetry();
        var telemetry = capture.Telemetry;
        var sut = new DbPolicy<RecordingDbConnection>(
            new DummyConnectionPool(),
            new AsyncLocalFlowContext<StorageConnectionEnvelopeBase<RecordingDbConnection>>(),
            telemetry);

        var result = await sut.ExecuteAsync((_, _) => Task.FromResult(true), operationName: "Orders.Load", cancellationToken: token);

        result.Should().BeTrue();
        capture.Logs.Should().Contain(log => log.Message.Contains("Finished policy execution"));
        capture.Metrics.Metrics.Should().Contain(metric => metric.Kind == MetricKind.Duration
                                                          && metric.Name.EndsWith(".execution_time")
                                                          && metric.HasTag("operation_name", "Orders.Load")
                                                          && metric.HasTag("success", true));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheCallbackFails_RecordsTheDurationWithSuccessFalse()
    {
        var token = TestContext.Current.CancellationToken;
        using var capture = new TestTelemetry();

        var act = () => Sut(capture).ExecuteAsync<bool>(
            (_, _) => throw new InvalidOperationException("boom"), "Orders.Save", token);

        await act.Should().ThrowAsync<InvalidOperationException>();
        capture.Metrics.Metrics.Should().ContainSingle(metric => metric.Kind == MetricKind.Duration
                                                                && metric.Name.EndsWith(MetricSuffix)
                                                                && metric.HasTag("operation_name", "Orders.Save")
                                                                && metric.HasTag("success", false));
    }

    [Fact]
    public async Task ExecuteAsync_WhenOnlyReleaseFails_ThrowsTheReleaseException()
    {
        using var capture = new TestTelemetry();
        var pool = new CountingConnectionPool { ReleaseFailure = new InvalidOperationException("release") };

        var act = () => Sut(pool, capture.Telemetry).ExecuteAsync((_, _) => Task.FromResult(true), "Orders.Save",
            TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<DbConnectionReleaseException>()).Which.InnerException.Should().BeSameAs(pool.ReleaseFailure);
        pool.ReleaseCount.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_WhenCallbackAndReleaseFail_PreservesBothFailures(bool cancel)
    {
        using var capture = new TestTelemetry();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var pool = new CountingConnectionPool { ReleaseFailure = new InvalidOperationException("release") };
        Exception failure = cancel ? new OperationCanceledException(source.Token) : new InvalidOperationException("callback");

        var task = Sut(pool, capture.Telemetry).ExecuteAsync<bool>((_, _) => {
            if (cancel)
            {
                source.Cancel();
            }
            throw failure;
        }, "Orders.Save", source.Token);

        var thrown = await Record.ExceptionAsync(() => task);
        Assert.Same(failure, thrown);
        Assert.Equal(cancel, task.IsCanceled);
        var cleanup = Assert.IsType<DbConnectionReleaseException>(failure.Data["DbPolicy.CleanupFailure"]);
        Assert.Same(pool.ReleaseFailure, cleanup.InnerException);
        pool.ReleaseCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_WhenBorrowedCallbackFails_LeavesReleaseToTheSession()
    {
        var token = TestContext.Current.CancellationToken;
        var pool = new CountingConnectionPool();
        var context = new AsyncLocalFlowContext<StorageConnectionEnvelopeBase<RecordingDbConnection>>();
        var policy = new DbPolicy<RecordingDbConnection>(pool, context);
        var borrowed = await pool.ConnectAsync(token);
        var failure = new InvalidOperationException("callback");

        var act = () => context.RunAsync(borrowed, () => policy.ExecuteAsync<bool>((connection, _) => {
            Assert.Same(borrowed, connection);
            throw failure;
        }, "Orders.Save", token), token);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        pool.ReleaseCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoConnectionCanBeAcquired_RecordsTheDurationWithSuccessFalse()
    {
        var token = TestContext.Current.CancellationToken;
        using var capture = new TestTelemetry();

        var act = () => Sut(capture, new FailingConnectionPool()).ExecuteAsync(
            (_, _) => Task.FromResult(true), "Orders.Load", token);

        await act.Should().ThrowAsync<DbConnectionAcquisitionException>();
        capture.Metrics.Metrics.Should().ContainSingle(metric => metric.Kind == MetricKind.Duration
                                                                && metric.Name.EndsWith(MetricSuffix)
                                                                && metric.HasTag("operation_name", "Orders.Load")
                                                                && metric.HasTag("success", false));
    }

    [Fact]
    public async Task ExecuteAsync_WithoutOperationName_TagsTheCallingMember()
    {
        var token = TestContext.Current.CancellationToken;
        using var capture = new TestTelemetry();

        await Sut(capture).ExecuteAsync((_, _) => Task.FromResult(true), cancellationToken: token);

        capture.Metrics.Metrics.Should().ContainSingle(metric =>
            metric.Name.EndsWith(MetricSuffix)
            && metric.HasTag("operation_name", nameof(ExecuteAsync_WithoutOperationName_TagsTheCallingMember))
            && metric.HasTag("success", true));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheRecorderThrows_ReleasesTheConnectionAndReturnsTheResult()
    {
        using var capture = new TestTelemetry();
        var pool = new CountingConnectionPool();
        var telemetry = new AppTelemetry(new CoreTelemetry(capture.Core.Logger, new ThrowingMetricRecorder()));

        var result = await Sut(pool, telemetry).ExecuteAsync((_, _) => Task.FromResult(42), "Orders.Load",
            TestContext.Current.CancellationToken);

        result.Should().Be(42);
        pool.ReleaseCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheRecorderAndTheCallbackThrow_ReleasesTheConnectionAndKeepsTheCallbacksException()
    {
        using var capture = new TestTelemetry();
        var pool = new CountingConnectionPool();
        var telemetry = new AppTelemetry(new CoreTelemetry(capture.Core.Logger, new ThrowingMetricRecorder()));
        var failure = new InvalidOperationException("boom");

        var act = () => Sut(pool, telemetry).ExecuteAsync<bool>((_, _) => throw failure, "Orders.Save",
            TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        pool.ReleaseCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_RecordsTheQueryTimeWithoutTheAcquisition()
    {
        using var capture = new TestTelemetry();
        var pool = new CountingConnectionPool(TimeSpan.FromMilliseconds(200));

        await Sut(pool, capture.Telemetry).ExecuteAsync((_, _) => Task.FromResult(true), "Orders.Load",
            TestContext.Current.CancellationToken);

        var total = capture.Metrics.Series("db_policy`1" + MetricSuffix).Should().ContainSingle().Which.Value;
        var query = capture.Metrics.Series("db_policy`1" + QueryTimeSuffix, new("success", true), new("operation_name", "Orders.Load"))
            .Should().ContainSingle().Which;
        query.Kind.Should().Be(MetricKind.Duration);
        (total - query.Value).Should().BeGreaterThan(0.1, "acquiring the connection took 200 ms");
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheCallbackFails_RecordsTheQueryTimeWithSuccessFalse()
    {
        using var capture = new TestTelemetry();

        var act = () => Sut(capture).ExecuteAsync<bool>((_, _) => throw new InvalidOperationException("boom"), "Orders.Save",
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>();
        capture.Metrics.Metrics.Should().ContainSingle(metric => metric.Name.EndsWith(QueryTimeSuffix)
                                                                && metric.HasTag("success", false));
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoConnectionCanBeAcquired_RecordsNoQueryTime()
    {
        using var capture = new TestTelemetry();

        var act = () => Sut(capture, new FailingConnectionPool()).ExecuteAsync((_, _) => Task.FromResult(true), "Orders.Load",
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<DbConnectionAcquisitionException>();
        capture.Metrics.Metrics.Should().NotContain(metric => metric.Name.EndsWith(QueryTimeSuffix));
    }

    [Theory]
    [InlineData(DbServiceKeys.Writer)]
    [InlineData(DbServiceKeys.Reader)]
    [InlineData(null)]
    public async Task ExecuteAsync_TagsTheQueryTimeWithThePoolKeyWhenThereIsOne(string? key)
    {
        using var capture = new TestTelemetry();

        await Sut(new CountingConnectionPool(), capture.Telemetry, key).ExecuteAsync((_, _) => Task.FromResult(true), "Orders.Load",
            TestContext.Current.CancellationToken);

        var query = capture.Metrics.Metrics.Should().ContainSingle(metric => metric.Name.EndsWith(QueryTimeSuffix)).Which;
        query.Tags.GetValueOrDefault("pool").Should().Be(key);
        query.Tags.ContainsKey("pool").Should().Be(key is not null);
    }
}
