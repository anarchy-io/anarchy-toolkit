using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Service.Http.Handler;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>Extensions for propagating correlation identifiers on outgoing HTTP clients.</summary>
public static class CorrelationIdHttpClientBuilderExtensions
{
    /// <summary>Adds a correlation handler to this client and registers default options if necessary.</summary>
    /// <param name="builder">The HTTP client builder.</param>
    /// <returns>The builder for chaining.</returns>
    /// <remarks>
    /// Add this handler after a retry handler to generate a new attempt id per retry when
    /// <see cref="CorrelationIdOptions.OutgoingAttemptId"/> is
    /// <see cref="OutgoingAttemptIdBehavior.NewPerCall"/>. Add it before retries to share one attempt id.
    /// </remarks>
    public static IHttpClientBuilder AddCorrelationId(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddCorrelationId();
        return builder.AddHttpMessageHandler(provider =>
            new CorrelationIdHandler(provider.GetRequiredService<CorrelationIdOptions>()));
    }
}
