using Amazon.SQS;
using Amazon.SQS.Model;
using Anarchy.Toolkit.Testing.Aws.Helpers.MessageBroker;
using Anarchy.Toolkit.Tests.Unit.Bootstrap.Infrastructure.Entity.Configuration;
using AwesomeAssertions;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Aws.Helpers.MessageBroker;

public sealed class SqsHelperTest
{
    [Fact]
    public async Task CreateQueue_WhenPrefixMatchesMultipleQueues_SelectsExactFinalPathSegment()
    {
        var queueName = $"orders-{Guid.NewGuid():N}";
        var exactUrl = $"https://sqs.example.test/123456789012/{queueName}/";
        var client = new Mock<IAmazonSQS>();
        client.Setup(sqs => sqs.ListQueuesAsync(queueName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListQueuesResponse
            {
                QueueUrls =
                [
                    $"https://sqs.example.test/123456789012/my{queueName}",
                    $"https://sqs.example.test/123456789012/{queueName}-archive",
                    exactUrl
                ]
            });

        var actual = await CreateQueueCore(client.Object, queueName);

        actual.Should().Be(exactUrl);
        client.Verify(sqs => sqs.CreateQueueAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateQueue_WhenThereIsNoExactMatch_CreatesAndCachesExpectedQueue()
    {
        var queueName = $"orders-{Guid.NewGuid():N}";
        var expectedUrl = $"https://sqs.example.test/123456789012/{queueName}";
        var client = new Mock<IAmazonSQS>();
        client.Setup(sqs => sqs.ListQueuesAsync(queueName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListQueuesResponse
            {
                QueueUrls =
                [
                    $"https://sqs.example.test/123456789012/my{queueName}",
                    $"https://sqs.example.test/123456789012/{queueName}-archive"
                ]
            });
        client.Setup(sqs => sqs.CreateQueueAsync(queueName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = expectedUrl });

        var first = await CreateQueueCore(client.Object, queueName);
        var cached = await CreateQueueCore(client.Object, queueName);

        first.Should().Be(expectedUrl);
        cached.Should().Be(expectedUrl);
        client.Verify(sqs => sqs.ListQueuesAsync(queueName, It.IsAny<CancellationToken>()), Times.Once);
        client.Verify(sqs => sqs.CreateQueueAsync(queueName, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateQueue_WhenCalledConcurrently_SynchronizesLookupAndCreation()
    {
        var queueName = $"parallel-{Guid.NewGuid():N}";
        var expectedUrl = $"https://sqs.example.test/123456789012/{queueName}";
        var listStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowListToComplete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new Mock<IAmazonSQS>();
        client.Setup(sqs => sqs.ListQueuesAsync(queueName, It.IsAny<CancellationToken>()))
            .Returns(async () => {
                listStarted.SetResult();
                await allowListToComplete.Task.WaitAsync(TestContext.Current.CancellationToken);
                return new ListQueuesResponse();
            });
        client.Setup(sqs => sqs.CreateQueueAsync(queueName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = expectedUrl });

        var first = CreateQueueCore(client.Object, queueName);
        await listStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        var second = CreateQueueCore(client.Object, queueName);
        allowListToComplete.SetResult();

        var actual = await Task.WhenAll(first, second).WaitAsync(TestContext.Current.CancellationToken);

        actual.Should().AllSatisfy(url => url.Should().Be(expectedUrl));
        client.Verify(sqs => sqs.ListQueuesAsync(queueName, It.IsAny<CancellationToken>()), Times.Once);
        client.Verify(sqs => sqs.CreateQueueAsync(queueName, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Task<string> CreateQueueCore(IAmazonSQS client, string queueName) =>
        SqsHelper<AppSettings>.CreateQueueCore(client, queueName, TestContext.Current.CancellationToken);
}
