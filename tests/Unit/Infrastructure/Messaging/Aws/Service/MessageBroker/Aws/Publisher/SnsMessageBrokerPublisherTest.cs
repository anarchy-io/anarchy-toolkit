using Amazon.SimpleNotificationService.Model;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker.Exceptions;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using static Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.SqsMessageBrokerPublisherTest;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

public class SnsMessageBrokerPublisherTest
{
    private static readonly AwsMessagingOptions Options = new("eu-west-1", "123456789012");

    [Fact]
    public async Task PublishAsync_RunsEnrichersInRegistrationOrderBeforeBuildingTheRequest()
    {
        var client = new SnsClientMocker();
        var publisher = new SnsMessageBrokerPublisher(client.Mock.Object, new SnsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("order", "first"), new SetEnricher("order", "second")]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", "body"), TestContext.Current.CancellationToken);

        client.PublishRequests.Single().MessageAttributes["order"].StringValue.Should().Be("second");
    }

    [Fact]
    public async Task PublishAsync_IncludesEnrichedAttributesInTheSizeCalculation()
    {
        var client = new SnsClientMocker();
        var body = new string('a', 262_144 - 100);
        var publisher = new SnsMessageBrokerPublisher(client.Mock.Object, new SnsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("padding", new string('b', 200))]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", body), TestContext.Current.CancellationToken);

        var sent = client.PublishRequests.Single();
        sent.Message.Should().NotBeEmpty().And.NotBe(body);
        sent.MessageAttributes.Should().ContainKey("CompressionData");
        sent.MessageAttributes["padding"].StringValue.Should().HaveLength(200);
    }

    [Fact]
    public async Task PublishAsync_Batch_EnrichesEachEntry()
    {
        var client = new SnsClientMocker();
        var publisher = new SnsMessageBrokerPublisher(client.Mock.Object, new SnsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("tenant", "t1")]);

        await publisher.PublishAsync([new OutboundMessage("1", "orders", "body"), new OutboundMessage("2", "orders", "body")],
            cancellationToken: TestContext.Current.CancellationToken);

        client.BatchRequests.Single().PublishBatchRequestEntries.Should().OnlyContain(e => e.MessageAttributes["tenant"].StringValue == "t1");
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
        var client = new SnsClientMocker(publishBatchAsync: (request, _) => Task.FromResult(new PublishBatchResponse
        {
            Failed = ++chunks > 1 || rejected == 0
                ? null
                : request.PublishBatchRequestEntries.TakeLast(rejected)
                    .Select(entry => new BatchResultErrorEntry { Id = entry.Id, Code = "InternalError", Message = "try again" })
                    .ToList()
        }));
        var publisher = new SnsMessageBrokerPublisher(client.Mock.Object, new SnsAwsPublisherRequestBuilder(Options),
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
            rejection.Message.Should().Contain("arn:aws:sns:eu-west-1:123456789012:orders").And.Contain("[1] InternalError: try again");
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
}
