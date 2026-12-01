using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using AwesomeAssertions;
using Moq;
using static Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.SqsMessageBrokerPublisherTest;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

public class SnsMessageBrokerPublisherTest
{
    private static readonly AwsMessagingOptions Options = new("eu-west-1", "123456789012");

    [Fact]
    public async Task PublishAsync_RunsEnrichersInRegistrationOrderBeforeBuildingTheRequest()
    {
        var client = new Mock<IAmazonSimpleNotificationService>();
        PublishRequest? sent = null;
        client.Setup(c => c.PublishAsync(It.IsAny<PublishRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PublishRequest request, CancellationToken _) => sent = request)
            .ReturnsAsync(new PublishResponse());
        var publisher = new SnsMessageBrokerPublisher(client.Object, new SnsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("order", "first"), new SetEnricher("order", "second")]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", "body"), TestContext.Current.CancellationToken);

        sent!.MessageAttributes["order"].StringValue.Should().Be("second");
    }

    [Fact]
    public async Task PublishAsync_IncludesEnrichedAttributesInTheSizeCalculation()
    {
        var client = new Mock<IAmazonSimpleNotificationService>();
        PublishRequest? sent = null;
        client.Setup(c => c.PublishAsync(It.IsAny<PublishRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PublishRequest request, CancellationToken _) => sent = request)
            .ReturnsAsync(new PublishResponse());
        var body = new string('a', 262_144 - 100);
        var publisher = new SnsMessageBrokerPublisher(client.Object, new SnsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("padding", new string('b', 200))]);

        await publisher.PublishAsync(new OutboundMessage("id", "orders", body), TestContext.Current.CancellationToken);

        sent!.Message.Should().BeEmpty();
        sent.MessageAttributes.Should().ContainKey("CompressionData");
        sent.MessageAttributes["padding"].StringValue.Should().HaveLength(200);
    }

    [Fact]
    public async Task PublishAsync_Batch_EnrichesEachEntry()
    {
        var client = new Mock<IAmazonSimpleNotificationService>();
        PublishBatchRequest? sent = null;
        client.Setup(c => c.PublishBatchAsync(It.IsAny<PublishBatchRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PublishBatchRequest request, CancellationToken _) => sent = request)
            .ReturnsAsync(new PublishBatchResponse());
        var publisher = new SnsMessageBrokerPublisher(client.Object, new SnsAwsPublisherRequestBuilder(Options),
            AppTelemetry.Null, [new SetEnricher("tenant", "t1")]);

        await publisher.PublishAsync([new OutboundMessage("1", "orders", "body"), new OutboundMessage("2", "orders", "body")],
            cancellationToken: TestContext.Current.CancellationToken);

        sent!.PublishBatchRequestEntries.Should().OnlyContain(e => e.MessageAttributes["tenant"].StringValue == "t1");
    }
}
