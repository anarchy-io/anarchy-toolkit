using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Kafka.Exceptions;
using Anarchy.Toolkit.Infrastructure.Messaging.Kafka.Service.MessageBroker;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Kafka.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>Registers a Kafka producer and publisher.</summary>
public static class KafkaServiceCollectionExtensions
{
    /// <summary>
    /// Registers a container-owned producer and the Kafka publisher, resolvable as <see cref="KafkaMessageBrokerPublisher"/>,
    /// keyed <see cref="MessageBrokerPublisherKeys.Kafka"/> <see cref="IMessageBrokerPublisher"/> and, when no other
    /// publisher was registered first, unkeyed <see cref="IMessageBrokerPublisher"/>. Register AppTelemetry separately.
    /// </summary>
    /// <remarks>All registrations use <c>TryAdd</c>, so services registered earlier are kept.</remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="config">The producer configuration.</param>
    /// <returns>The same <paramref name="services"/> instance for chaining.</returns>
    /// <exception cref="KafkaNullArgumentException"><paramref name="config"/> is null.</exception>
    public static IServiceCollection AddKafkaMessageBroker(this IServiceCollection services, ProducerConfig config)
    {
        if (config is null)
        {
            throw new KafkaNullArgumentException(nameof(config));
        }

        services.TryAddSingleton<IProducer<string, string>>(_ => new ProducerBuilder<string, string>(config).Build());
        services.TryAddSingleton(sp => new KafkaMessageBrokerPublisher(
            sp.GetRequiredService<IProducer<string, string>>(), sp.GetRequiredService<AppTelemetry>(),
            sp.GetServices<IOutboundMessageEnricher>()));
        services.TryAddKeyedSingleton<IMessageBrokerPublisher>(MessageBrokerPublisherKeys.Kafka,
            (sp, _) => sp.GetRequiredService<KafkaMessageBrokerPublisher>());
        services.TryAddSingleton<IMessageBrokerPublisher>(sp => sp.GetRequiredService<KafkaMessageBrokerPublisher>());
        return services;
    }
}
