using Amazon.SQS;
using Amazon.SQS.Model;
using Moq;
using System.Collections.Concurrent;

namespace Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;

/// <summary>
/// Creates a Moq SQS client that records send attempts and allows their outcomes to be configured.
/// </summary>
/// <remarks>
/// The mock never calls AWS or Moto and does not prove delivery. Successful response objects are returned by default;
/// callbacks can instead return failures, cancellation or scenario-specific responses.
/// </remarks>
public sealed class SqsClientMocker
{
    private readonly ConcurrentQueue<SendMessageRequest> _sendRequests = new();
    private readonly ConcurrentQueue<SendMessageBatchRequest> _batchRequests = new();

    /// <summary>
    /// Creates a configured SQS client mock.
    /// </summary>
    /// <param name="sendMessageAsync">Optional callback for each single-message send attempt.</param>
    /// <param name="sendMessageBatchAsync">Optional callback for each batch send attempt.</param>
    public SqsClientMocker(
        Func<SendMessageRequest, CancellationToken, Task<SendMessageResponse>>? sendMessageAsync = null,
        Func<SendMessageBatchRequest, CancellationToken, Task<SendMessageBatchResponse>>? sendMessageBatchAsync = null)
    {
        Mock = new Mock<IAmazonSQS>();
        Mock.Setup(client => client.SendMessageAsync(It.IsAny<SendMessageRequest>(), It.IsAny<CancellationToken>()))
            .Returns((SendMessageRequest request, CancellationToken cancellationToken) => {
                _sendRequests.Enqueue(request);
                return sendMessageAsync?.Invoke(request, cancellationToken)
                       ?? Task.FromResult(new SendMessageResponse());
            });
        Mock.Setup(client => client.SendMessageBatchAsync(
                It.IsAny<SendMessageBatchRequest>(), It.IsAny<CancellationToken>()))
            .Returns((SendMessageBatchRequest request, CancellationToken cancellationToken) => {
                _batchRequests.Enqueue(request);
                return sendMessageBatchAsync?.Invoke(request, cancellationToken)
                       ?? Task.FromResult(new SendMessageBatchResponse());
            });
    }

    /// <summary>The configured mock, available for additional setup and verification.</summary>
    public Mock<IAmazonSQS> Mock { get; }

    /// <summary>A snapshot of captured single-message send attempts.</summary>
    public IReadOnlyList<SendMessageRequest> SendRequests => _sendRequests.ToArray();

    /// <summary>A snapshot of captured batch send attempts.</summary>
    public IReadOnlyList<SendMessageBatchRequest> BatchRequests => _batchRequests.ToArray();
}
