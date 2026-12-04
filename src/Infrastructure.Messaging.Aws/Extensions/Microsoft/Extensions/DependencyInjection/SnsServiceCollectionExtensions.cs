using Amazon.SimpleNotificationService;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.RequestBuilder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SnsBatchRequest = Amazon.SimpleNotificationService.Model.PublishBatchRequest;
using SnsRequest = Amazon.SimpleNotificationService.Model.PublishRequest;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registration helpers for the AWS SNS message-broker publisher.
/// </summary>
public static class SnsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SNS message-broker publisher, its request builder and the
    /// underlying <see cref="IAmazonSimpleNotificationService"/> client.
    /// </summary>
    /// <param name="services">The service collection to add registrations to.</param>
    /// <param name="options">
    /// The AWS account/region context used to build topic ARNs.
    /// </param>
    /// <returns>The same <paramref name="services"/> instance for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Replaces any registered <see cref="AwsMessagingOptions"/> with <paramref name="options"/> (an explicit argument
    /// wins). Every other registration uses <c>TryAdd</c>, so a service registered earlier is kept: a scoped
    /// <see cref="IAmazonSimpleNotificationService"/> using the default AWS credential and region resolution (and
    /// <see cref="AwsMessagingOptions.ServiceUrl"/> when set), a scoped <see cref="SnsAwsPublisherRequestBuilder"/>
    /// using <see cref="AwsMessagingOptions.Compression"/>, a scoped <see cref="SnsMessageBrokerPublisher"/> and a
    /// keyed (<see cref="MessageBrokerPublisherKeys.Topic"/>) <see cref="IMessageBrokerPublisher"/>.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code language="csharp">
    /// services.AddSnsMessageBroker(new AwsMessagingOptions("eu-west-1", "123456789012"));
    ///
    /// public class OrderNotifier([FromKeyedServices(MessageBrokerPublisherKeys.Topic)] IMessageBrokerPublisher publisher) { }
    /// </code>
    /// </example>
    public static IServiceCollection AddSnsMessageBroker(this IServiceCollection services, AwsMessagingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        services.Replace(ServiceDescriptor.Singleton(options));

        AddClients(services);
        AddRequestBuilders(services);
        AddMessagePublishers(services);

        return services;
    }

    private static void AddClients(IServiceCollection services)
    {
        services.TryAddScoped<IAmazonSimpleNotificationService>(sp => {
            var options = sp.GetRequiredService<AwsMessagingOptions>();
            return string.IsNullOrWhiteSpace(options.ServiceUrl)
                ? new AmazonSimpleNotificationServiceClient()
                : new AmazonSimpleNotificationServiceClient(new AmazonSimpleNotificationServiceConfig
                {
                    ServiceURL = options.ServiceUrl,
                    AuthenticationRegion = options.Region
                });
        });
    }

    private static void AddRequestBuilders(IServiceCollection services)
    {
        services.TryAddScoped<IAwsPublisherRequestBuilder<SnsRequest, SnsBatchRequest>>(sp => {
            var options = sp.GetRequiredService<AwsMessagingOptions>();
            return new SnsAwsPublisherRequestBuilder(options, options.Compression);
        });
    }

    private static void AddMessagePublishers(IServiceCollection services)
    {
        services.TryAddScoped<IAwsMessageBrokerPublisher<SnsRequest>>(sp => new SnsMessageBrokerPublisher(
            sp.GetRequiredService<IAmazonSimpleNotificationService>(),
            sp.GetRequiredService<IAwsPublisherRequestBuilder<SnsRequest, SnsBatchRequest>>(),
            sp.GetRequiredService<AppTelemetry>(),
            sp.GetServices<IOutboundMessageEnricher>(),
            sp.GetRequiredService<AwsMessagingOptions>()));
        services.TryAddKeyedScoped<IMessageBrokerPublisher>(MessageBrokerPublisherKeys.Topic,
            (sp, _) => sp.GetRequiredService<IAwsMessageBrokerPublisher<SnsRequest>>());
    }
}
