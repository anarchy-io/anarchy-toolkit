using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>Compatibility forwarder for correlation message-enricher registration.</summary>
[Obsolete("Use Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection.CorrelationMessageEnricherServiceCollectionExtensions instead.")]
public static class CorrelationMessageEnricherServiceCollectionExtensions
{
    /// <summary>Adds the correlation message enricher from Infrastructure.CorrelationId.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same <paramref name="services"/> instance for chaining.</returns>
    [Obsolete("Use the CorrelationId package's AddCorrelationMessageEnricher extension instead.")]
    public static IServiceCollection AddCorrelationMessageEnricher(this IServiceCollection services) =>
        Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection
            .CorrelationMessageEnricherServiceCollectionExtensions.AddCorrelationMessageEnricher(services);
}
