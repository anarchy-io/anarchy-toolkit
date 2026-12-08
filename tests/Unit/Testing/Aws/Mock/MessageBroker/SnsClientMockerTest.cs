using Amazon.SimpleNotificationService.Model;
using Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Aws.Mock.MessageBroker;

public sealed class SnsClientMockerTest
{
    [Fact]
    public async Task Mock_CapturesSingleAndBatchRequests()
    {
        var response = new PublishResponse();
        var mocker = new SnsClientMocker((_, _) => Task.FromResult(response));
        var request = new PublishRequest { TopicArn = "arn:aws:sns:eu-west-1:123456789012:orders", Message = "body" };
        var batchRequest = new PublishBatchRequest { TopicArn = request.TopicArn };

        var actual = await mocker.Mock.Object.PublishAsync(request, CancellationToken.None);
        await mocker.Mock.Object.PublishBatchAsync(batchRequest, CancellationToken.None);

        actual.Should().BeSameAs(response);
        mocker.PublishRequests.Should().ContainSingle().Which.Should().BeSameAs(request);
        mocker.BatchRequests.Should().ContainSingle().Which.Should().BeSameAs(batchRequest);
    }

    [Fact]
    public async Task Mock_WhenConfiguredFailureOccurs_RecordsAttemptAndPropagatesFailure()
    {
        var failure = new InvalidOperationException("SNS unavailable");
        var mocker = new SnsClientMocker((_, _) => Task.FromException<PublishResponse>(failure));

        var act = () => mocker.Mock.Object.PublishAsync(new PublishRequest(), CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        mocker.PublishRequests.Should().ContainSingle();
    }
}
