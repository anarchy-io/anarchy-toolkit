using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Enricher;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>Registration helpers for the opt-in <see cref="CorrelationMessageEnricher"/>.</summary>
public static class CorrelationMessageEnricherServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="CorrelationMessageEnricher"/> to the <see cref="IOutboundMessageEnricher"/> set (once), so the
    /// publishers add the ambient correlation and attempt ids as message attributes.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same <paramref name="services"/> instance for chaining.</returns>
    /// <remarks>
    /// Uses the registered <see cref="CorrelationIdOptions"/>; when none is registered, a default instance is added with
    /// <c>TryAdd</c>.
    /// </remarks>
    /// <example>
    /// <code language="csharp">
    /// services.AddSnsMessageBroker(options).AddCorrelationMessageEnricher();
    /// </code>
    /// </example>
    public static IServiceCollection AddCorrelationMessageEnricher(this IServiceCollection services)
    {
        services.TryAddSingleton(new CorrelationIdOptions());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IOutboundMessageEnricher, CorrelationMessageEnricher>());

        return services;
    }
}
