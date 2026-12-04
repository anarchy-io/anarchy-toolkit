using Amazon.SQS;
using Amazon.SQS.Model;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registration helpers for the AWS SQS message-broker publisher.
/// </summary>
public static class SqsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SQS <see cref="IAmazonSQS"/> client, the SQS request builder and the
    /// <see cref="SqsMessageBrokerPublisher"/> against the message-broker publisher abstraction.
    /// </summary>
    /// <param name="services">The service collection to add registrations to.</param>
    /// <param name="options">The AWS account/region context used to build queue URLs.</param>
    /// <returns>The same <paramref name="services"/> instance for chaining.</returns>
    /// <remarks>
    /// Replaces any registered <see cref="AwsMessagingOptions"/> with <paramref name="options"/> (an explicit argument
    /// wins). Every other registration uses <c>TryAdd</c>, so a service registered earlier is kept: a scoped
    /// <see cref="IAmazonSQS"/> using the default AWS credential and region resolution (and
    /// <see cref="AwsMessagingOptions.ServiceUrl"/> when set), a scoped <see cref="SqsAwsPublisherRequestBuilder"/>
    /// using <see cref="AwsMessagingOptions.Compression"/>, a scoped <see cref="SqsMessageBrokerPublisher"/> and a
    /// keyed (<see cref="MessageBrokerPublisherKeys.Queue"/>) <see cref="IMessageBrokerPublisher"/>.
    /// </remarks>
    /// <example>
    /// <code language="csharp">
    /// services.AddSqsMessageBroker(new AwsMessagingOptions("eu-west-1", "123456789012"));
    ///
    /// public class OrderSender([FromKeyedServices(MessageBrokerPublisherKeys.Queue)] IMessageBrokerPublisher publisher) { }
    /// </code>
    /// </example>
    public static IServiceCollection AddSqsMessageBroker(this IServiceCollection services, AwsMessagingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        services.Replace(ServiceDescriptor.Singleton(options));

        services.TryAddScoped<IAmazonSQS>(sp => {
            var messagingOptions = sp.GetRequiredService<AwsMessagingOptions>();
            return string.IsNullOrWhiteSpace(messagingOptions.ServiceUrl)
                ? new AmazonSQSClient()
                : new AmazonSQSClient(new AmazonSQSConfig
                {
                    ServiceURL = messagingOptions.ServiceUrl,
                    AuthenticationRegion = messagingOptions.Region
                });
        });

        services.TryAddScoped<IAwsPublisherRequestBuilder<SendMessageRequest, SendMessageBatchRequest>>(sp => {
            var messagingOptions = sp.GetRequiredService<AwsMessagingOptions>();
            return new SqsAwsPublisherRequestBuilder(messagingOptions, messagingOptions.Compression);
        });

        services.TryAddScoped<IAwsMessageBrokerPublisher<SendMessageRequest>>(sp => new SqsMessageBrokerPublisher(
            sp.GetRequiredService<IAmazonSQS>(),
            sp.GetRequiredService<IAwsPublisherRequestBuilder<SendMessageRequest, SendMessageBatchRequest>>(),
            sp.GetRequiredService<AppTelemetry>(),
            sp.GetServices<IOutboundMessageEnricher>(),
            sp.GetRequiredService<AwsMessagingOptions>()));

        services.TryAddKeyedScoped<IMessageBrokerPublisher>(MessageBrokerPublisherKeys.Queue,
            (sp, _) => sp.GetRequiredService<IAwsMessageBrokerPublisher<SendMessageRequest>>());

        return services;
    }
}
