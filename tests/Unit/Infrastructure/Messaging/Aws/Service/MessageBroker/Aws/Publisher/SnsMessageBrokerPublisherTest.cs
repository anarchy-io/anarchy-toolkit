using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;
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
}
