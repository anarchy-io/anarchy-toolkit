using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Testing.Db.Fake;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Persistence.Db.Service.Storage.Database;

public class ResilienceDbPolicyTest
{
    private const string RetryMetric = "db_async_retry_policy_builder.on_retry.retry";

    private sealed class DummyConnectionPool()
        : DbConnectionPoolBase<RecordingDbConnection>(DataStorageInstanceType.Reader, "Data Source=dummy")
    {
        protected override RecordingDbConnection CreateConnection(string connectionString) => new(connectionString);
    }

    [Fact]
    public async Task ExecuteAsync_WithASharedRetryBuilder_TagsRetriesWithEachPolicysPoolKey()
    {
        using var capture = new TestTelemetry();
        var builder = Builder(capture, TimeSpan.Zero);

        await ExecuteFailingOnceAsync(Sut(builder, capture, DbServiceKeys.Writer));
        await ExecuteFailingOnceAsync(Sut(builder, capture, DbServiceKeys.Reader));
        await ExecuteFailingOnceAsync(Sut(builder, capture, null));

        var retries = capture.Metrics.Named(RetryMetric);
        retries.Select(metric => metric.Tags.GetValueOrDefault("pool"))
            .Should().Equal(DbServiceKeys.Writer, DbServiceKeys.Reader, null);
        retries.Should().OnlyContain(metric => metric.HasTag("attempt", 1));
        retries[2].Tags.Should().NotContainKey("pool");
    }

    [Fact]
    public async Task ExecuteAsync_WhenRetrying_RecordsOneQueryTimeWithoutTheBackoff()
    {
        using var capture = new TestTelemetry();

        await ExecuteFailingOnceAsync(Sut(Builder(capture, TimeSpan.FromMilliseconds(200)), capture, null));

        var total = capture.Metrics.Metrics.Should().ContainSingle(metric => metric.Name.EndsWith(".execution_time")).Which;
        var query = capture.Metrics.Metrics.Should().ContainSingle(metric => metric.Name.EndsWith(".query_time")).Which;
        query.HasTag("success", true).Should().BeTrue();
        (total.Value - query.Value).Should().BeGreaterThan(0.1, "the back-off took 200 ms");
    }

    private static DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect> Builder(TestTelemetry capture,
                                                                                          TimeSpan backoff) =>
        new(new DbResilienceOptions(RetryCount: 1) { BackoffBase = backoff }, capture.Telemetry);

    private static ResilienceDbPolicy<RecordingDbConnection> Sut(IAsyncRetryPolicyBuilder<RecordingDbConnection> builder,
                                                                 TestTelemetry capture, string? poolKey) =>
        new(builder, new DummyConnectionPool(),
            new AsyncLocalFlowContext<StorageConnectionEnvelopeBase<RecordingDbConnection>>(), capture.Telemetry, poolKey);

    private static async Task ExecuteFailingOnceAsync(ResilienceDbPolicy<RecordingDbConnection> policy)
    {
        var attempts = 0;
        await policy.ExecuteAsync((_, _) => {
            attempts++;
            return attempts == 1
                ? throw new InvalidOperationException("transient")
                : Task.FromResult(attempts);
        }, "Orders.Load", TestContext.Current.CancellationToken);

        attempts.Should().Be(2);
    }
}
