using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;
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

    internal sealed class SetEnricher(string name, string value) : IOutboundMessageEnricher
    {
        public OutboundMessage Enrich(OutboundMessage message) =>
            message.WithAttributes(new Dictionary<string, string>(message.Attributes) { [name] = value });
    }
}
