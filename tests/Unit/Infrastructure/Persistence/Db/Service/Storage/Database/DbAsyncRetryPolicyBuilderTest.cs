using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Testing.Db.Fake;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Persistence.Db.Service.Storage.Database;

public class DbAsyncRetryPolicyBuilderTest
{
    private static DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect> Sut() =>
        new(new DbResilienceOptions(RetryCount: 1));

    [Fact]
    public async Task Build_RetriesExceptionsTheDialectClassifiesAsTransient()
    {
        var attempts = 0;

        var result = await Sut().Build().ExecuteAsync(_ => {
            attempts++;
            return attempts == 1
                ? throw new InvalidOperationException("transient")
                : ValueTask.FromResult(attempts);
        }, TestContext.Current.CancellationToken);

        result.Should().Be(2);
    }

    [Fact]
    public async Task Build_DoesNotRetryNonTransientExceptions()
    {
        var attempts = 0;

        var act = async () => await Sut().Build().ExecuteAsync(_ => {
            attempts++;
            return ValueTask.FromException(new TimeoutException("not transient for this dialect"));
        }, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<TimeoutException>();
        attempts.Should().Be(1);
    }

    [Fact]
    public async Task Build_WhenRetrying_LogsThroughTheInjectedTelemetry()
    {
        var token = TestContext.Current.CancellationToken;
        using var telemetry = new TestTelemetry();
        var attempts = 0;
        var pipeline = new DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>(
            new DbResilienceOptions(RetryCount: 1), telemetry.Telemetry).Build();

        var result = await pipeline.ExecuteAsync(_ => {
            attempts++;
            return attempts == 1
                ? throw new InvalidOperationException("transient")
                : ValueTask.FromResult(attempts);
        }, token);

        result.Should().Be(2);
        telemetry.Logs.Should().Contain(log => log.Message.Contains("Retry operation attempt 1"));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 4)]
    [InlineData(2, 8)]
    public void RetryDelay_WithDefaultOptions_IsTwoToThePowerOfAttemptPlusOneSeconds(int attempt, int expectedSeconds)
    {
        DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>.RetryDelay(new DbResilienceOptions(3), attempt)
            .Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public void RetryDelay_UsesTheBackoffBaseAndCapsAtTheMaximum()
    {
        var options = new DbResilienceOptions(5)
        {
            BackoffBase = TimeSpan.FromMilliseconds(100),
            MaximumBackoff = TimeSpan.FromMilliseconds(300)
        };

        DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>.RetryDelay(options, 0)
            .Should().Be(TimeSpan.FromMilliseconds(100));
        DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>.RetryDelay(options, 1)
            .Should().Be(TimeSpan.FromMilliseconds(200));
        DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>.RetryDelay(options, 5)
            .Should().Be(TimeSpan.FromMilliseconds(300));
    }

    [Fact]
    public void RetryDelay_WithJitter_StaysWithinHalfAndOneAndAHalfTimesTheDelay()
    {
        var options = new DbResilienceOptions(3) { UseJitter = true };

        for (var i = 0; i < 100; i++)
        {
            DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>.RetryDelay(options, 1)
                .Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(2)).And.BeLessThan(TimeSpan.FromSeconds(6));
        }
    }

    [Fact]
    public async Task Build_RetriesTheAdditionalTransientErrors()
    {
        var attempts = 0;
        var options = new DbResilienceOptions(1)
        {
            BackoffBase = TimeSpan.Zero,
            AdditionalTransientErrors = [exception => exception is TimeoutException]
        };

        var result = await new DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>(options).Build()
            .ExecuteAsync(_ => {
                attempts++;
                return attempts == 1
                    ? throw new TimeoutException("transient for these options")
                    : ValueTask.FromResult(attempts);
            }, TestContext.Current.CancellationToken);

        result.Should().Be(2);
    }

    [Fact]
    public async Task Build_WhenRetrying_CountsEachRetryWithABoundedAttempt()
    {
        using var telemetry = new TestTelemetry();
        var calls = 0;
        var pipeline = new DbAsyncRetryPolicyBuilder<RecordingDbConnection, TestDbDialect>(
            new DbResilienceOptions(RetryCount: 6) { BackoffBase = TimeSpan.Zero }, telemetry.Telemetry).Build();

        await pipeline.ExecuteAsync(_ => {
            calls++;
            return calls <= 6
                ? throw new InvalidOperationException("transient")
                : ValueTask.FromResult(calls);
        }, TestContext.Current.CancellationToken);

        var retries = telemetry.Metrics.Named("db_async_retry_policy_builder.on_retry.retry");
        retries.Select(metric => metric.Tags["attempt"]).Should().Equal(1, 2, 3, 4, 5, 5);
        retries.Should().OnlyContain(metric => metric.Kind == MetricKind.Counter && !metric.Tags.ContainsKey("pool"));
    }
}
