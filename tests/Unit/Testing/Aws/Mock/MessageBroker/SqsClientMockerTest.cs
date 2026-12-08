using Amazon.SQS.Model;
using Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Aws.Mock.MessageBroker;

public sealed class SqsClientMockerTest
{
    [Fact]
    public async Task Mock_CapturesSingleAndBatchRequestsAndForwardsCancellation()
    {
        var cancellationToken = new CancellationToken(canceled: true);
        var response = new SendMessageResponse();
        CancellationToken callbackToken = default;
        var mocker = new SqsClientMocker((_, token) => {
            callbackToken = token;
            return Task.FromResult(response);
        });
        var request = new SendMessageRequest { QueueUrl = "https://example.test/queue", MessageBody = "body" };
        var batchRequest = new SendMessageBatchRequest { QueueUrl = "https://example.test/queue" };

        var actual = await mocker.Mock.Object.SendMessageAsync(request, cancellationToken);
        await mocker.Mock.Object.SendMessageBatchAsync(batchRequest, cancellationToken);

        actual.Should().BeSameAs(response);
        callbackToken.Should().Be(cancellationToken);
        mocker.SendRequests.Should().ContainSingle().Which.Should().BeSameAs(request);
        mocker.BatchRequests.Should().ContainSingle().Which.Should().BeSameAs(batchRequest);
    }

    [Fact]
    public async Task Mock_WhenConfiguredFailureOccurs_RecordsAttemptAndPropagatesFailure()
    {
        var failure = new InvalidOperationException("SQS unavailable");
        var mocker = new SqsClientMocker((_, _) => Task.FromException<SendMessageResponse>(failure));

        var act = () => mocker.Mock.Object.SendMessageAsync(new SendMessageRequest(), CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        mocker.SendRequests.Should().ContainSingle();
    }
}
