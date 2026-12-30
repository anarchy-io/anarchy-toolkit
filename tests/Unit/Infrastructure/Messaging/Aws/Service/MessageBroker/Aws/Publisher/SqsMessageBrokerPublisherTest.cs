using Amazon.SQS.Model;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker.Exceptions;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

public class SqsMessageBrokerPublisherTest
{
    private static readonly AwsMessagingOptions Options = new("eu-west-1", "123456789012");

    [Fact]
    public async Task PublishAsync_RunsEnrichersInRegistrationOrderBeforeBuildingTheRequest()
    {
        var client = new SqsClientMocker();
        var publisher = new SqsMessageBrokerPublisher(client.Mock.Object, new SqsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("order", "first"), new SetEnricher("order", "second")]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", "body"), TestContext.Current.CancellationToken);

        client.SendRequests.Single().MessageAttributes["order"].StringValue.Should().Be("second");
    }

    [Fact]
    public async Task PublishAsync_IncludesEnrichedAttributesInTheSizeCalculation()
    {
        var client = new SqsClientMocker();
        var body = new string('a', 262_144 - 100);
        var publisher = new SqsMessageBrokerPublisher(client.Mock.Object, new SqsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("padding", new string('b', 200))]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", body), TestContext.Current.CancellationToken);

        var sent = client.SendRequests.Single();
        sent.MessageBody.Should().NotBeEmpty().And.NotBe(body);
        sent.MessageAttributes.Should().ContainKey("CompressionData");
        sent.MessageAttributes["padding"].StringValue.Should().HaveLength(200);
    }

    [Fact]
    public async Task PublishAsync_Batch_EnrichesEachEntryAndUsesTheConfiguredBatchSize()
    {
        var client = new SqsClientMocker();
        var publisher = new SqsMessageBrokerPublisher(client.Mock.Object, new SqsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("tenant", "t1")], Options with { BatchSize = 2 });
        var messages = Enumerable.Range(0, 5).Select(i => new OutboundMessage($"{i}", "orders", "body")).ToArray();

        await publisher.PublishAsync(messages, cancellationToken: TestContext.Current.CancellationToken);

        client.BatchRequests.Select(b => b.Entries.Count).Should().Equal(2, 2, 1);
        client.BatchRequests.SelectMany(b => b.Entries).Should()
            .OnlyContain(e => e.MessageAttributes["tenant"].StringValue == "t1");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task PublishAsync_Batch_FailsOnlyTheEntriesAwsRejects(int rejected, bool continueOnFailure)
    {
        using var telemetry = new TestTelemetry();
        var chunks = 0;
        var client = new SqsClientMocker(sendMessageBatchAsync: (request, _) => Task.FromResult(new SendMessageBatchResponse
        {
            Failed = ++chunks > 1 || rejected == 0
                ? null
                : request.Entries.TakeLast(rejected)
                    .Select(entry => new BatchResultErrorEntry { Id = entry.Id, Code = "InternalError", Message = "try again" })
                    .ToList()
        }));
        var publisher = new SqsMessageBrokerPublisher(client.Mock.Object, new SqsAwsPublisherRequestBuilder(Options),
            telemetry.Telemetry, null, Options with { BatchSize = 2 });
        var messages = Enumerable.Range(0, 3).Select(i => new OutboundMessage($"{i}", "orders", "body")).ToArray();
        var callbacks = new List<bool>();

        var act = () => publisher.PublishAsync(messages, null,
            (success, _, _) => {
                callbacks.Add(success);
                return Task.CompletedTask;
            },
            continueOnFailure, TestContext.Current.CancellationToken);

        if (rejected == 0)
        {
            await act.Should().NotThrowAsync();
        }
        else
        {
            var exception = (await act.Should().ThrowAsync<MessageBatchPublishException>()).Which;
            exception.FailedMessageCount.Should().Be(rejected);
            var rejection = exception.InnerException.Should().BeOfType<MessageBatchEntriesRejectedException>().Which;
            rejection.RejectedEntries.Should().Equal(
                Enumerable.Range(2 - rejected, rejected).Select(i => new RejectedBatchEntry(i, "InternalError", "try again")));
            rejection.Message.Should().Contain("https://sqs.eu-west-1.amazonaws.com/123456789012/orders").And.Contain("[1] InternalError: try again");
        }

        var secondChunkSent = rejected == 0 || continueOnFailure;
        bool[] expectedCallbacks = secondChunkSent ? [rejected == 0, true] : [false];
        callbacks.Should().Equal(expectedCallbacks);

        var expectedPublished = 2 - rejected + (secondChunkSent ? 1 : 0);
        foreach (var perChunk in new[] { true, false })
        {
            SumCount(telemetry, perChunk, success: true).Should().Be(expectedPublished);
            SumCount(telemetry, perChunk, success: false).Should().Be(rejected);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Constructor_WhenBatchSizeIsOutOfRange_Throws(int batchSize)
    {
        var act = () => new SqsMessageBrokerPublisher(new SqsClientMocker().Mock.Object, new SqsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, null, Options with { BatchSize = batchSize });

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RequestBuilder_WhenServiceUrlIsSet_BuildsTheQueueUrlFromIt()
    {
        var builder = new SqsAwsPublisherRequestBuilder(Options with { ServiceUrl = "http://localhost:4566/" });

        builder.FromOutboundMessage(new OutboundMessage("id", "orders", "body")).QueueUrl
            .Should().Be("http://localhost:4566/123456789012/orders");
    }

    internal static double SumCount(TestTelemetry telemetry, bool perChunk, bool success) =>
        telemetry.Metrics.Metrics.Where(metric => metric.Kind == MetricKind.Counter
            && metric.Name.EndsWith("execution_count", StringComparison.Ordinal)
            && metric.Name.Contains(".chunk.", StringComparison.Ordinal) == perChunk
            && metric.HasTag("success", success)).Sum(metric => metric.Value);

    internal sealed class SetEnricher(string name, string value) : IOutboundMessageEnricher
    {
        public OutboundMessage Enrich(OutboundMessage message) =>
            message.WithAttributes(new Dictionary<string, string>(message.Attributes) { [name] = value });
    }
}
