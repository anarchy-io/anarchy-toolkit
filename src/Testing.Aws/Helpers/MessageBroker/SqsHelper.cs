using Amazon.Lambda.SQSEvents;
using Amazon.Runtime;
using Amazon.SQS;
using Amazon.SQS.Model;
using Anarchy.Toolkit.Bootstrap.Aws.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Testing.Helpers.Tests;
using System.Collections.Concurrent;

namespace Anarchy.Toolkit.Testing.Aws.Helpers.MessageBroker;

/// <summary>
/// Lightweight SQS helper for building <see cref="SQSEvent"/> instances and for
/// receiving/purging/creating queues (typically against Moto).
/// </summary>
/// <typeparam name="TAppSettings">
/// The consumer's concrete application settings type, whose test settings provide the SQS endpoint.
/// </typeparam>
/// <remarks>
/// The client uses dummy <c>test</c>/<c>test</c> credentials, region <c>eu-west-1</c>, and the
/// <c>Aws.EndpointSqs</c> setting from <see cref="Anarchy.Toolkit.Testing.Helpers.Tests.TestHelper.TestSettings{TAppSettings}"/>.
/// Queue URLs are cached per <typeparamref name="TAppSettings"/> and queue creation is synchronized so parallel callers
/// reuse the same lookup/create operation.
/// </remarks>
/// <example>
/// <code language="csharp">
/// await SqsHelper&lt;AppSettings&gt;.PurgeQueue("orders-queue");
/// // ... run code that publishes to the queue ...
/// var received = await SqsHelper&lt;AppSettings&gt;.ReceiveMessagesFromQueue("orders-queue");
/// var sqsEvent = SqsHelper&lt;AppSettings&gt;.CreateSqsEvent(received.Messages);
/// </code>
/// </example>
public class SqsHelper<TAppSettings>
    where TAppSettings : class, IAwsAppSettings
{
    /// <summary>
    /// The shared SQS client, pointed at the configured test SQS endpoint (e.g. Moto).
    /// </summary>
    public static readonly AmazonSQSClient SqsClient = new(
        new BasicAWSCredentials("test", "test"),
        new AmazonSQSConfig
        {
            ServiceURL = TestHelper.TestSettings<TAppSettings>().Aws.EndpointSqs,
            AuthenticationRegion = "eu-west-1"
        });

    private static readonly ConcurrentDictionary<string, string> QueueUrls = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> QueueCreationLocks = new(StringComparer.Ordinal);

    /// <summary>
    /// Builds an <see cref="SQSEvent"/> from a collection of SQS <see cref="Message"/> instances.
    /// </summary>
    /// <param name="messages">The source SQS messages.</param>
    /// <returns>The constructed <see cref="SQSEvent"/>.</returns>
    /// <remarks>
    /// Useful to feed messages received from a real queue into a Lambda SQS handler under test. The event source ARN is
    /// the placeholder <c>test-queue-arn</c> and the region <c>eu-west-1</c>.
    /// </remarks>
    public static SQSEvent CreateSqsEvent(IEnumerable<Message> messages)
    {
        return new SQSEvent
        {
            Records = messages.Select(m => new SQSEvent.SQSMessage
            {
                MessageId = m.MessageId,
                ReceiptHandle = m.ReceiptHandle,
                Body = m.Body,
                Attributes = m.Attributes,
                EventSource = "aws:sqs",
                EventSourceArn = "test-queue-arn",
                AwsRegion = "eu-west-1",
                MessageAttributes = m.MessageAttributes.ToDictionary(
                        kvp => kvp.Key,
                        kvp => new SQSEvent.MessageAttribute
                        {
                            StringValue = kvp.Value.StringValue,
                            BinaryValue = kvp.Value.BinaryValue,
                            DataType = kvp.Value.DataType,
                            StringListValues = kvp.Value.StringListValues,
                            BinaryListValues = kvp.Value.BinaryListValues
                        })
            })
                .ToList()
        };
    }

    /// <summary>
    /// Receives up to 10 messages from the named queue, creating it first if unknown.
    /// </summary>
    /// <param name="queueName">The SQS queue name.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>The receive response, including all message and system attributes. Long polling waits up to 1 second.</returns>
    public static async Task<ReceiveMessageResponse> ReceiveMessagesFromQueue(
        string queueName, CancellationToken cancellationToken = default)
    {
        var queueUrl = await CreateQueue(queueName, cancellationToken);

        return await SqsClient.ReceiveMessageAsync(new ReceiveMessageRequest
        {
            QueueUrl = queueUrl,
            MaxNumberOfMessages = 10,
            WaitTimeSeconds = 1,
            MessageAttributeNames = ["All"],
            MessageSystemAttributeNames = ["All"]
        }, cancellationToken);
    }

    /// <summary>
    /// Purges all messages from the named queue, creating it first if unknown.
    /// </summary>
    /// <param name="queueName">The SQS queue name.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>A task that completes when the purge request has been accepted.</returns>
    public static async Task PurgeQueue(string queueName, CancellationToken cancellationToken = default)
    {
        var queueUrl = await CreateQueue(queueName, cancellationToken);
        await SqsClient.PurgeQueueAsync(queueUrl, cancellationToken);
    }

    /// <summary>
    /// Ensures the named queue exists and returns its URL, caching the result.
    /// </summary>
    /// <param name="queueName">The SQS queue name.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>The queue URL.</returns>
    /// <remarks>
    /// Existing queues are matched by their exact final URL path segment. The client determines the endpoint and account.
    /// Parallel callers for the same queue share one lookup/create transition.
    /// </remarks>
    public static Task<string> CreateQueue(string queueName, CancellationToken cancellationToken = default) =>
        CreateQueueCore(SqsClient, queueName, cancellationToken);

    internal static async Task<string> CreateQueueCore(
        IAmazonSQS client,
        string queueName,
        CancellationToken cancellationToken)
    {
        if (QueueUrls.TryGetValue(queueName, out var cachedQueueUrl))
        {
            return cachedQueueUrl;
        }

        var creationLock = QueueCreationLocks.GetOrAdd(queueName, static _ => new SemaphoreSlim(1, 1));
        await creationLock.WaitAsync(cancellationToken);
        try
        {
            if (QueueUrls.TryGetValue(queueName, out cachedQueueUrl))
            {
                return cachedQueueUrl;
            }

            var existingQueues = await client.ListQueuesAsync(queueName, cancellationToken);
            var queueUrl = existingQueues.QueueUrls?
                .FirstOrDefault(candidate => HasQueueName(candidate, queueName));

            if (queueUrl is null)
            {
                var queue = await client.CreateQueueAsync(queueName, cancellationToken);
                queueUrl = queue.QueueUrl;
            }

            QueueUrls[queueName] = queueUrl;
            return queueUrl;
        }
        finally
        {
            creationLock.Release();
        }
    }

    private static bool HasQueueName(string? queueUrl, string queueName)
    {
        if (!Uri.TryCreate(queueUrl, UriKind.Absolute, out var queueUri))
        {
            return false;
        }

        var path = queueUri.AbsolutePath.TrimEnd('/');
        return string.Equals(Uri.UnescapeDataString(path[(path.LastIndexOf('/') + 1)..]), queueName, StringComparison.Ordinal);
    }
}
