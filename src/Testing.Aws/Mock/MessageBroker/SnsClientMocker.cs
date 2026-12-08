using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Moq;
using System.Collections.Concurrent;

namespace Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;

/// <summary>
/// Creates a Moq SNS client that records publish attempts and allows their outcomes to be configured.
/// </summary>
/// <remarks>
/// The mock never calls AWS or Moto and does not prove delivery. Successful response objects are returned by default;
/// callbacks can instead return failures, cancellation or scenario-specific responses.
/// </remarks>
public sealed class SnsClientMocker
{
    private readonly ConcurrentQueue<PublishRequest> _publishRequests = new();
    private readonly ConcurrentQueue<PublishBatchRequest> _batchRequests = new();

    /// <summary>
    /// Creates a configured SNS client mock.
    /// </summary>
    /// <param name="publishAsync">Optional callback for each single-message publish attempt.</param>
    /// <param name="publishBatchAsync">Optional callback for each batch publish attempt.</param>
    public SnsClientMocker(
        Func<PublishRequest, CancellationToken, Task<PublishResponse>>? publishAsync = null,
        Func<PublishBatchRequest, CancellationToken, Task<PublishBatchResponse>>? publishBatchAsync = null)
    {
        Mock = new Mock<IAmazonSimpleNotificationService>();
        Mock.Setup(client => client.PublishAsync(It.IsAny<PublishRequest>(), It.IsAny<CancellationToken>()))
            .Returns((PublishRequest request, CancellationToken cancellationToken) => {
                _publishRequests.Enqueue(request);
                return publishAsync?.Invoke(request, cancellationToken)
                       ?? Task.FromResult(new PublishResponse());
            });
        Mock.Setup(client => client.PublishBatchAsync(It.IsAny<PublishBatchRequest>(), It.IsAny<CancellationToken>()))
            .Returns((PublishBatchRequest request, CancellationToken cancellationToken) => {
                _batchRequests.Enqueue(request);
                return publishBatchAsync?.Invoke(request, cancellationToken)
                       ?? Task.FromResult(new PublishBatchResponse());
            });
    }

    /// <summary>The configured mock, available for additional setup and verification.</summary>
    public Mock<IAmazonSimpleNotificationService> Mock { get; }

    /// <summary>A snapshot of captured single-message publish attempts.</summary>
    public IReadOnlyList<PublishRequest> PublishRequests => _publishRequests.ToArray();

    /// <summary>A snapshot of captured batch publish attempts.</summary>
    public IReadOnlyList<PublishBatchRequest> BatchRequests => _batchRequests.ToArray();
}
