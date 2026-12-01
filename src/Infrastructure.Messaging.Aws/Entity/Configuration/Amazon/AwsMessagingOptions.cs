using Anarchy.Toolkit.Infrastructure.Messaging.Aws.ValueSet.MessageBroker;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;

/// <summary>
/// Options that generalize the AWS account/region context required to build
/// destination addresses (topic/queue ARNs) for AWS message-broker publishers.
/// Concrete Sns/Sqs request builders consume this instead of an application
/// specific settings type.
/// </summary>
/// <param name="Region">The AWS region identifier (e.g. "eu-west-1").</param>
/// <param name="AccountId">The AWS account identifier the destinations live in.</param>
/// <example>
/// <code language="csharp">
/// // Local development against Moto.
/// services.AddSqsMessageBroker(new AwsMessagingOptions("eu-west-1", "123456789012") {
///     ServiceUrl = "http://localhost:4566"
/// });
/// </code>
/// </example>
public sealed record AwsMessagingOptions(string Region, string AccountId)
{
    /// <summary>The largest batch AWS SNS and SQS accept: 10 entries.</summary>
    public const int AwsMaxBatchSize = 10;

    /// <summary>
    /// Gets the number of messages sent per batch request, between 1 and <see cref="AwsMaxBatchSize"/>.
    /// </summary>
    /// <value>Defaults to <see cref="AwsMaxBatchSize"/>.</value>
    public int BatchSize { get; init; } = AwsMaxBatchSize;

    /// <summary>Gets the compression applied to messages above the AWS size limit.</summary>
    /// <value>Defaults to <see cref="CompressionType.Gzip"/>.</value>
    public CompressionType Compression { get; init; } = CompressionType.Gzip;

    /// <summary>
    /// Gets the service URL used by the default SNS and SQS clients and for SQS queue URLs, for example a local Moto
    /// endpoint. <see langword="null"/> uses the AWS endpoints of <see cref="Region"/>.
    /// </summary>
    /// <value>Defaults to <see langword="null"/>.</value>
    public string? ServiceUrl { get; init; }
}
