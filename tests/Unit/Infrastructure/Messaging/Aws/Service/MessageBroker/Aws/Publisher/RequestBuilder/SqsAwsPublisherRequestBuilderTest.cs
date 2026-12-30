using Amazon.Lambda.SQSEvents;
using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Helpers.Dates;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Helpers.MessageBroker;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.ValueSet.MessageBroker;
using Anarchy.Toolkit.Testing;
using Anarchy.Toolkit.Testing.Aws.Fixture;
using Anarchy.Toolkit.Testing.Helpers.Tests;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;

public class SqsAwsPublisherRequestBuilderTest : TestCaseBase
{
    private const string NotGoodBeforeTimestamp = "NotGoodBeforeTimestamp";

    private static readonly AwsMessagingOptions FixtureOptions =
        new(AwsRegion.EuropeIreland.ToDescription(), "123456789012");

    public static SqsAwsPublisherRequestBuilder Sut() => new(FixtureOptions);

    [Fact]
    public void FromOutboundMessage_WhenStandardQueue_BuildsExpectedSendMessageRequest()
    {
        // Arrange
        const string destination = "test-queue";
        const string body = "{\"foo\":\"bar\"}";

        var fixtureOutbound = new OutboundMessage(
            id: TestHelper.RandomId(),
            destination: destination,
            message: body,
            partitionKey: null,
            deduplicationId: TestHelper.RandomId(),
            attributes: new Dictionary<string, string> { ["Foo"] = "Bar" });

        var expectedQueueUrl =
            $"https://sqs.{FixtureOptions.Region}.amazonaws.com/{FixtureOptions.AccountId}/{destination}";

        // Act
        var result = Sut().FromOutboundMessage(fixtureOutbound);

        // Assert
        result.QueueUrl.Should().Be(expectedQueueUrl);
        result.MessageBody.Should().Be(body);
        result.MessageGroupId.Should().BeNull();
        result.MessageDeduplicationId.Should().BeNull();

        result.MessageAttributes.Should().ContainKey("Foo");
        result.MessageAttributes["Foo"].DataType.Should().Be("String");
        result.MessageAttributes["Foo"].StringValue.Should().Be("Bar");
    }

    [Fact]
    public void FromOutboundMessage_WhenFifoQueue_SetsFifoProperties()
    {
        // Arrange
        const string destination = "test-queue.fifo";
        const string body = "{\"foo\":\"bar\"}";
        const string partitionKey = "partition-key";
        var deduplicationId = TestHelper.RandomId();

        var fixtureOutbound = new OutboundMessage(
            id: TestHelper.RandomId(),
            destination: destination,
            message: body,
            partitionKey: partitionKey,
            deduplicationId: deduplicationId,
            attributes: new Dictionary<string, string>());

        // Act
        var result = Sut().FromOutboundMessage(fixtureOutbound);

        // Assert
        result.MessageGroupId.Should().Be(partitionKey);
        result.MessageDeduplicationId.Should().Be(deduplicationId);
    }

    [Fact]
    public void FromOutboundMessage_WhenMessageTooLargeAndCompressionDisabled_Throws()
    {
        // Arrange
        var largeBody = new string('a', 300_000); // > 256 KB
        var fixtureOutbound = new OutboundMessage(
            id: TestHelper.RandomId(),
            destination: "large-queue",
            message: largeBody,
            partitionKey: null,
            deduplicationId: TestHelper.RandomId(),
            attributes: new Dictionary<string, string>());

        var sut = new SqsAwsPublisherRequestBuilder(FixtureOptions, CompressionType.Uncompressed);

        // Act
        var act = () => sut.FromOutboundMessage(fixtureOutbound);

        // Assert
        act.Should()
            .Throw<ArgumentException>()
            .WithMessage("Message body is too large to be sent without compression*");
    }

    [Fact]
    public void FromOutboundMessage_WhenMessageTooLargeWithCompression_AddsCompressionAttributes()
    {
        // Arrange
        var largeBody = new string('a', 300_000); // > 256 KB
        var fixtureOutbound = new OutboundMessage(
            id: TestHelper.RandomId(),
            destination: "large-queue",
            message: largeBody,
            partitionKey: null,
            deduplicationId: TestHelper.RandomId(),
            attributes: new Dictionary<string, string> { ["Existing"] = "Attr" });

        var sut = new SqsAwsPublisherRequestBuilder(FixtureOptions, CompressionType.Gzip);

        // Act
        var result = sut.FromOutboundMessage(fixtureOutbound);

        // Assert
        result.MessageBody.Should().HaveLength(64, "AWS rejects empty bodies, so the SHA-256 of the payload is sent");
        result.MessageAttributes.Should().ContainKey("Existing");
        result.MessageAttributes.Should().ContainKey("CompressionType");
        result.MessageAttributes.Should().ContainKey("CompressionData");

        var compressionTypeAttr = result.MessageAttributes["CompressionType"];
        compressionTypeAttr.DataType.Should().Be("String");
        compressionTypeAttr.StringValue.Should().Be(CompressionType.Gzip.ToDescription());

        var compressionDataAttr = result.MessageAttributes["CompressionData"];
        compressionDataAttr.DataType.Should().Be("Binary");
        compressionDataAttr.BinaryValue.Should().NotBeNull();
        compressionDataAttr.BinaryValue.Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public void FromOutboundMessage_WhenNotGoodBeforeTimestampIsInNearFuture_SetsPositiveDelaySeconds()
    {
        // Arrange
        var target = DateHelper.Now().AddSeconds(30);
        var fixtureOutbound = new OutboundMessage(
            id: TestHelper.RandomId(),
            destination: "test-queue",
            message: "{\"foo\":\"bar\"}",
            partitionKey: null,
            deduplicationId: TestHelper.RandomId(),
            attributes: new Dictionary<string, string>
            {
                [NotGoodBeforeTimestamp] = target.ToString("O")
            });

        // Act
        var result = Sut().FromOutboundMessage(fixtureOutbound);

        // Assert
        // Allow a bit of drift between constructing the timestamp and calling DateHelper.Now()
        result.DelaySeconds.Should().BeGreaterThan(0);
        result.DelaySeconds.Should().BeLessThanOrEqualTo(30);
    }

    [Fact]
    public void FromOutboundMessage_WhenBatchInput_BuildsSendMessageBatchRequest()
    {
        // Arrange
        const string destination = "test-queue";
        var messages = new[] {
            new OutboundMessage(
                id: TestHelper.RandomId(),
                destination: destination,
                message: "{\"foo\":\"bar\"}",
                partitionKey: null,
                deduplicationId: TestHelper.RandomId(),
                attributes: new Dictionary<string, string>()),
            new OutboundMessage(
                id: TestHelper.RandomId(),
                destination: destination,
                message: "{\"foo\":\"baz\"}",
                partitionKey: null,
                deduplicationId: TestHelper.RandomId(),
                attributes: new Dictionary<string, string>())
        };

        // Act
        var result = Sut().FromOutboundMessage(messages);

        // Assert
        result.QueueUrl.Should().Contain(destination);
        result.Entries.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(CompressionType.Gzip, false)]
    [InlineData(CompressionType.Gzip, true)]
    [InlineData(CompressionType.Zlib, false)]
    [InlineData(CompressionType.Zlib, true)]
    public void FromOutboundMessage_WhenCompressed_RoundTripsTheOriginalBody(CompressionType compression, bool batch)
    {
        var body = $"{{\"data\":\"{new string('é', 200_000)}\"}}";
        var outbound = new OutboundMessage(TestHelper.RandomId(), "large", body);
        var sut = new SqsAwsPublisherRequestBuilder(FixtureOptions, compression);

        var (sentBody, attributes) = batch
            ? sut.FromOutboundMessage([outbound]).Entries.Select(entry => (entry.MessageBody, entry.MessageAttributes)).Single()
            : (sut.FromOutboundMessage(outbound).MessageBody, sut.FromOutboundMessage(outbound).MessageAttributes);

        var received = SqsMessageFixture.BaseMessage(withRandomAttributes: false);
        received.Body = sentBody;
        received.MessageAttributes = attributes.ToDictionary(pair => pair.Key, pair => new SQSEvent.MessageAttribute
        {
            DataType = pair.Value.DataType,
            StringValue = pair.Value.StringValue,
            BinaryValue = pair.Value.BinaryValue
        });

        var result = InboundMessageMapper.FromSqs(received);

        attributes.Should().ContainKey("CompressionData");
        result.Message.Should().Be(body);
    }

    [Fact]
    public void FromOutboundMessage_WhenCompressed_SendsADistinctBodyPerContentForContentBasedDeduplication()
    {
        var first = new OutboundMessage(TestHelper.RandomId(), "large.fifo", new string('a', 300_000), "group");
        var second = new OutboundMessage(TestHelper.RandomId(), "large.fifo", new string('b', 300_000), "group");

        var bodies = Sut().FromOutboundMessage([first, second, first]).Entries.Select(entry => entry.MessageBody).ToArray();

        bodies[0].Should().NotBe(bodies[1]).And.Be(bodies[2]);
    }
}
