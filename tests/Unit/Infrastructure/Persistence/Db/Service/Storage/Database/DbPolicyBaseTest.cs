using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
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
}
