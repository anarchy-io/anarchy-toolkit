using Amazon.SQS;
using Amazon.SQS.Model;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using AwesomeAssertions;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

public class SqsMessageBrokerPublisherTest
{
    private static readonly AwsMessagingOptions Options = new("eu-west-1", "123456789012");

    [Fact]
    public async Task PublishAsync_RunsEnrichersInRegistrationOrderBeforeBuildingTheRequest()
    {
        var client = new Mock<IAmazonSQS>();
        SendMessageRequest? sent = null;
        client.Setup(c => c.SendMessageAsync(It.IsAny<SendMessageRequest>(), It.IsAny<CancellationToken>()))
            .Callback((SendMessageRequest request, CancellationToken _) => sent = request)
            .ReturnsAsync(new SendMessageResponse());
        var publisher = new SqsMessageBrokerPublisher(client.Object, new SqsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("order", "first"), new SetEnricher("order", "second")]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", "body"), TestContext.Current.CancellationToken);

        sent!.MessageAttributes["order"].StringValue.Should().Be("second");
    }

    [Fact]
    public async Task PublishAsync_IncludesEnrichedAttributesInTheSizeCalculation()
    {
        var client = new Mock<IAmazonSQS>();
        SendMessageRequest? sent = null;
        client.Setup(c => c.SendMessageAsync(It.IsAny<SendMessageRequest>(), It.IsAny<CancellationToken>()))
            .Callback((SendMessageRequest request, CancellationToken _) => sent = request)
            .ReturnsAsync(new SendMessageResponse());
        var body = new string('a', 262_144 - 100);
        var publisher = new SqsMessageBrokerPublisher(client.Object, new SqsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("padding", new string('b', 200))]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", body), TestContext.Current.CancellationToken);

        sent!.MessageBody.Should().BeEmpty();
        sent.MessageAttributes.Should().ContainKey("CompressionData");
        sent.MessageAttributes["padding"].StringValue.Should().HaveLength(200);
    }

    [Fact]
    public async Task PublishAsync_Batch_EnrichesEachEntryAndUsesTheConfiguredBatchSize()
    {
        var client = new Mock<IAmazonSQS>();
        var batches = new List<SendMessageBatchRequest>();
        client.Setup(c => c.SendMessageBatchAsync(It.IsAny<SendMessageBatchRequest>(), It.IsAny<CancellationToken>()))
            .Callback((SendMessageBatchRequest request, CancellationToken _) => batches.Add(request))
            .ReturnsAsync(new SendMessageBatchResponse());
        var publisher = new SqsMessageBrokerPublisher(client.Object, new SqsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("tenant", "t1")], Options with { BatchSize = 2 });
        var messages = Enumerable.Range(0, 5).Select(i => new OutboundMessage($"{i}", "orders", "body")).ToArray();

        await publisher.PublishAsync(messages, cancellationToken: TestContext.Current.CancellationToken);

        batches.Select(b => b.Entries.Count).Should().Equal(2, 2, 1);
        batches.SelectMany(b => b.Entries).Should()
            .OnlyContain(e => e.MessageAttributes["tenant"].StringValue == "t1");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Constructor_WhenBatchSizeIsOutOfRange_Throws(int batchSize)
    {
        var act = () => new SqsMessageBrokerPublisher(Mock.Of<IAmazonSQS>(), new SqsAwsPublisherRequestBuilder(Options),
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

    internal sealed class SetEnricher(string name, string value) : IOutboundMessageEnricher
    {
        public OutboundMessage Enrich(OutboundMessage message) =>
            message.WithAttributes(new Dictionary<string, string>(message.Attributes) { [name] = value });
    }
}
