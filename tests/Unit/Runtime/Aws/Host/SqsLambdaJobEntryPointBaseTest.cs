using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using Anarchy.Toolkit.Core.Exceptions;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Runtime;
using Anarchy.Toolkit.Runtime.Aws.Host;
using Anarchy.Toolkit.Runtime.Aws.Host.Exceptions;
using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Testing.Aws.Fixture;
using Anarchy.Toolkit.Testing.Aws.Fixture.Amazon.Lambda;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Aws.Host;

public class SqsLambdaJobEntryPointBaseTest
{
    private const string HeartbeatMetric = "lambda_job_entry_point.invoke_async.heartbeat";
    private const string CorrelationAttribute = "X-Test-Correlation";

    [Fact]
    public async Task HandleAsync_WhenEveryMessageSucceeds_ReturnsNoFailures()
    {
        using var telemetry = SqsJobStartup.Reset();
        await using var entryPoint = new TestSqsEntryPoint();
        var sqsEvent = EventOf(Message(), SqsMessageFixture.WithGzipBody(new { OrderId = 2 }));

        var response = await entryPoint.HandleAsync(sqsEvent, new LambdaContextFixture());

        response.BatchItemFailures.Should().BeEmpty();
        entryPoint.Handled.Select(m => m.Id).Should().Equal(sqsEvent.Records.Select(r => r.MessageId));
        entryPoint.Handled[1].Message.Should().Contain("OrderId");
        telemetry.Logs.Select(l => l.Property("MessageId")).Should().Contain(sqsEvent.Records.Select(r => r.MessageId));
        telemetry.Logs.Should().NotContain(l => l.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task HandleAsync_WhenAMessageThrows_ReportsOnlyItAndHandlesTheRest()
    {
        using var telemetry = SqsJobStartup.Reset();
        var sqsEvent = EventOf(Message(), Message(), Message());
        var failedId = sqsEvent.Records[1].MessageId;
        var failure = new InvalidOperationException("boom");
        await using var entryPoint = new TestSqsEntryPoint(
            (_, message) => message.Id == failedId ? Task.FromException(failure) : Task.CompletedTask);

        var response = await entryPoint.HandleAsync(sqsEvent, new LambdaContextFixture());

        FailedIds(response).Should().Equal(failedId);
        entryPoint.Handled.Should().HaveCount(3);
        var error = telemetry.Logs.Should().ContainSingle(l => l.Level == LogLevel.Error).Which;
        error.Exception.Should().BeSameAs(failure);
        error.Property("MessageId").Should().Be(failedId);
    }

    [Fact]
    public async Task HandleAsync_WhenAMessageIsNonRetryable_AcknowledgesItAndLogsAnError()
    {
        using var telemetry = SqsJobStartup.Reset();
        var sqsEvent = EventOf(Message());
        var failure = new NonRetryableMessageException("unknown event type");
        await using var entryPoint = new TestSqsEntryPoint((_, _) => Task.FromException(failure));

        var response = await entryPoint.HandleAsync(sqsEvent, new LambdaContextFixture());

        response.BatchItemFailures.Should().BeEmpty();
        var error = telemetry.Logs.Should().ContainSingle(l => l.Level == LogLevel.Error).Which;
        error.Exception.Should().BeSameAs(failure);
        error.Property("MessageId").Should().Be(sqsEvent.Records[0].MessageId);
    }

    [Fact]
    public async Task HandleAsync_WhenAMessageIsCancelled_ReportsItAndHandlesTheRest()
    {
        using var telemetry = SqsJobStartup.Reset();
        var sqsEvent = EventOf(Message(), Message());
        var cancelledId = sqsEvent.Records[0].MessageId;
        await using var entryPoint = new TestSqsEntryPoint(
            (_, message) => message.Id == cancelledId
                ? Task.FromException(new OperationCanceledException())
                : Task.CompletedTask);

        var response = await entryPoint.HandleAsync(sqsEvent, new LambdaContextFixture());

        FailedIds(response).Should().Equal(cancelledId);
        entryPoint.Handled.Should().HaveCount(2);
    }

    [Fact]
    public async Task HandleAsync_WhenAMessageCannotBeMapped_ReportsOnlyIt()
    {
        using var telemetry = SqsJobStartup.Reset();
        await using var entryPoint = new TestSqsEntryPoint();
        var unmappable = SqsMessageFixture.BaseMessage();
        var valid = Message();

        var response = await entryPoint.HandleAsync(EventOf(unmappable, valid), new LambdaContextFixture());

        FailedIds(response).Should().Equal(unmappable.MessageId);
        entryPoint.Handled.Select(m => m.Id).Should().Equal(valid.MessageId);
        var error = telemetry.Logs.Should().ContainSingle(l => l.Level == LogLevel.Error).Which;
        error.Exception.Should().BeOfType<EmptyArgumentException>();
        error.Property("MessageId").Should().Be(unmappable.MessageId);
    }

    [Fact]
    public async Task HandleAsync_AppliesTheCorrelationScopeOfEachMessage()
    {
        using var telemetry = SqsJobStartup.Reset();
        var correlated = Message();
        correlated.MessageAttributes[CorrelationAttribute] =
            new SQSEvent.MessageAttribute { DataType = "String", StringValue = "correlation-1" };
        var seen = new List<string?>();
        await using var entryPoint = new TestSqsEntryPoint((_, _) => {
            seen.Add(CorrelationContext.CorrelationId);
            return Task.FromException(new InvalidOperationException("boom"));
        });

        await entryPoint.HandleAsync(EventOf(correlated, Message()), new LambdaContextFixture());

        seen.Should().HaveCount(2);
        seen[0].Should().Be("correlation-1");
        seen[1].Should().NotBeNullOrEmpty().And.NotBe("correlation-1");
        telemetry.Logs.Where(l => l.Level == LogLevel.Error).Select(l => l.Property("CorrelationId"))
            .Should().Equal(seen);
    }

    [Fact]
    public async Task HandleAsync_SharesOneScopePerInvocationAndDisposesIt()
    {
        using var telemetry = SqsJobStartup.Reset();
        var probes = new List<ScopeProbe>();
        var disposedWhileHandling = false;
        await using var entryPoint = new TestSqsEntryPoint((services, _) => {
            var probe = services.GetRequiredService<ScopeProbe>();
            disposedWhileHandling |= probe.Disposed;
            probes.Add(probe);
            return Task.FromException(new InvalidOperationException("boom"));
        });

        await entryPoint.HandleAsync(EventOf(Message(), Message()), new LambdaContextFixture());
        await entryPoint.HandleAsync(EventOf(Message()), new LambdaContextFixture());

        disposedWhileHandling.Should().BeFalse();
        probes.Should().HaveCount(3).And.OnlyContain(p => p.Disposed);
        probes[1].Should().BeSameAs(probes[0]);
        probes[2].Should().NotBeSameAs(probes[0]);
    }

    [Fact]
    public async Task HandleAsync_WhenAMessageThrows_StillRecordsASuccessfulHeartbeat()
    {
        using var telemetry = SqsJobStartup.Reset();
        await using var entryPoint = new TestSqsEntryPoint(
            (_, _) => Task.FromException(new InvalidOperationException("boom")));

        await entryPoint.HandleAsync(EventOf(Message()), new LambdaContextFixture());

        var beats = telemetry.Metrics.Named(HeartbeatMetric);
        beats.Select(b => b.Tags["phase"]).Should().Equal("start", "end");
        beats[1].Tags["success"].Should().Be(true);
    }

    [Fact]
    public async Task HandleAsync_WhenTheEventHasNoRecordList_ThrowsInsteadOfAcknowledging()
    {
        using var telemetry = SqsJobStartup.Reset();
        await using var entryPoint = new TestSqsEntryPoint();

        var act = () => entryPoint.HandleAsync(new SQSEvent { Records = null! }, new LambdaContextFixture());

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private static SQSEvent.SQSMessage Message() => SqsMessageFixture.WithUncompressedBody(new { OrderId = 1 });

    private static SQSEvent EventOf(params SQSEvent.SQSMessage[] records) => new() { Records = [.. records] };

    private static IEnumerable<string> FailedIds(SQSBatchResponse response) =>
        response.BatchItemFailures.Select(f => f.ItemIdentifier);

    private sealed class ScopeProbe : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class SqsJobStartup(IHostEnvironment environment, IConfiguration configuration) : IStartup
    {
        private static TestTelemetry _telemetry = new();

        public static TestTelemetry Reset() => _telemetry = new TestTelemetry();

        public void ConfigureServices(IServiceCollection services)
        {
            _ = (environment, configuration);
            services.AddSingleton(_telemetry.Telemetry);
            services.AddSingleton(new CorrelationIdOptions { CorrelationIdAttributeName = CorrelationAttribute });
            services.AddScoped<ScopeProbe>();
            services.AddHeartbeat();
        }
    }

    private sealed class TestSqsEntryPoint(Func<IServiceProvider, InboundMessage, Task>? handler = null)
        : SqsLambdaJobEntryPointBase<SqsJobStartup>
    {
        public List<InboundMessage> Handled { get; } = [];

        protected override Task HandleMessageAsync(
            IServiceProvider services, InboundMessage message, ILambdaContext context)
        {
            Handled.Add(message);
            return handler?.Invoke(services, message) ?? Task.CompletedTask;
        }
    }
}
