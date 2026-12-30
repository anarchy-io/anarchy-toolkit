using Amazon.SQS;
using Amazon.SQS.Model;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

/// <summary>
/// AWS SQS implementation of the message-broker publisher. Registered by <c>AddSqsMessageBroker</c> and exposed as the
/// keyed (<c>"queue"</c>) <c>IMessageBrokerPublisher</c>.
/// </summary>
/// <param name="clientSqs">The SQS client.</param>
/// <param name="builderPublisherRequest">Builds SQS requests from outbound messages.</param>
/// <param name="telemetry">The application telemetry used for logging and metrics.</param>
/// <param name="enrichers">The registered outbound message enrichers, run before each request is built.</param>
/// <param name="options">The messaging options; supplies <see cref="AwsMessagingOptions.BatchSize"/>.</param>
public class SqsMessageBrokerPublisher(
    IAmazonSQS clientSqs,
    IAwsPublisherRequestBuilder<SendMessageRequest, SendMessageBatchRequest> builderPublisherRequest,
    AppTelemetry telemetry,
    IEnumerable<IOutboundMessageEnricher>? enrichers,
    AwsMessagingOptions? options = null)
    : AwsMessageBrokerPublisherBase<SendMessageRequest, SendMessageBatchRequest>(builderPublisherRequest, telemetry, enrichers,
        options?.BatchSize ?? AwsMessagingOptions.AwsMaxBatchSize)
{
    /// <summary>Creates a publisher without enrichers and with the AWS batch limit of 10.</summary>
    /// <param name="clientSqs">The SQS client.</param>
    /// <param name="builderPublisherRequest">Builds SQS requests from outbound messages.</param>
    /// <param name="telemetry">The application telemetry used for logging and metrics.</param>
    public SqsMessageBrokerPublisher(IAmazonSQS clientSqs,
                                     IAwsPublisherRequestBuilder<SendMessageRequest, SendMessageBatchRequest> builderPublisherRequest,
                                     AppTelemetry telemetry)
        : this(clientSqs, builderPublisherRequest, telemetry, null)
    {
    }

    /// <inheritdoc/>
    protected override async Task SendRequestAsync(SendMessageRequest request, CancellationToken cancellationToken)
    {
        await clientSqs.SendMessageAsync(request, cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="MessageBatchEntriesRejectedException">AWS rejected one or more entries of the batch.</exception>
    protected override async Task SendBatchRequestAsync(SendMessageBatchRequest batchRequest,
                                                        CancellationToken cancellationToken)
    {
        var response = await clientSqs.SendMessageBatchAsync(batchRequest, cancellationToken);

        if (response.Failed is { Count: > 0 } failed)
        {
            throw new MessageBatchEntriesRejectedException(
                [.. failed.Select(entry => new RejectedBatchEntry(
                    batchRequest.Entries.FindIndex(sent => sent.Id == entry.Id), entry.Code, entry.Message))],
                batchRequest.QueueUrl);
        }
    }
}
