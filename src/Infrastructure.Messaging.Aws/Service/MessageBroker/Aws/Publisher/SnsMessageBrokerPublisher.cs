using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

/// <summary>
/// AWS SNS implementation of the message-broker publisher. Registered by <c>AddSnsMessageBroker</c> and exposed as the
/// keyed (<c>"topic"</c>) <c>IMessageBrokerPublisher</c>.
/// </summary>
/// <param name="clientSns">The SNS client.</param>
/// <param name="builderPublisherRequest">Builds SNS requests from outbound messages.</param>
/// <param name="telemetry">The application telemetry used for logging and metrics.</param>
/// <param name="enrichers">The registered outbound message enrichers, run before each request is built.</param>
/// <param name="options">The messaging options; supplies <see cref="AwsMessagingOptions.BatchSize"/>.</param>
public class SnsMessageBrokerPublisher(
    IAmazonSimpleNotificationService clientSns,
    IAwsPublisherRequestBuilder<PublishRequest, PublishBatchRequest> builderPublisherRequest,
    AppTelemetry telemetry,
    IEnumerable<IOutboundMessageEnricher>? enrichers,
    AwsMessagingOptions? options = null)
    : AwsMessageBrokerPublisherBase<PublishRequest, PublishBatchRequest>(builderPublisherRequest, telemetry, enrichers,
        options?.BatchSize ?? AwsMessagingOptions.AwsMaxBatchSize)
{
    /// <summary>Creates a publisher without enrichers and with the AWS batch limit of 10.</summary>
    /// <param name="clientSns">The SNS client.</param>
    /// <param name="builderPublisherRequest">Builds SNS requests from outbound messages.</param>
    /// <param name="telemetry">The application telemetry used for logging and metrics.</param>
    public SnsMessageBrokerPublisher(IAmazonSimpleNotificationService clientSns,
                                     IAwsPublisherRequestBuilder<PublishRequest, PublishBatchRequest> builderPublisherRequest,
                                     AppTelemetry telemetry)
        : this(clientSns, builderPublisherRequest, telemetry, null)
    {
    }

    /// <inheritdoc/>
    protected override async Task SendRequestAsync(PublishRequest request, CancellationToken cancellationToken)
    {
        await clientSns.PublishAsync(request, cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="MessageBatchEntriesRejectedException">AWS rejected one or more entries of the batch.</exception>
    protected override async Task SendBatchRequestAsync(PublishBatchRequest batchRequest,
                                                        CancellationToken cancellationToken)
    {
        var response = await clientSns.PublishBatchAsync(batchRequest, cancellationToken);

        if (response.Failed is { Count: > 0 } failed)
        {
            throw new MessageBatchEntriesRejectedException(
                [.. failed.Select(entry => new RejectedBatchEntry(
                    batchRequest.PublishBatchRequestEntries.FindIndex(sent => sent.Id == entry.Id), entry.Code, entry.Message))],
                batchRequest.TopicArn);
        }
    }
}
