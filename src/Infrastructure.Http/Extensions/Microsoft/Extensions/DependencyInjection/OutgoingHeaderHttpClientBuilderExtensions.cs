using Anarchy.Toolkit.Infrastructure.Http.Service.Http.Handler;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Infrastructure.Http.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>Extensions for forwarding ambient values on outgoing HTTP clients.</summary>
public static class OutgoingHeaderHttpClientBuilderExtensions
{
    /// <summary>Adds a handler that evaluates and forwards a header on this client.</summary>
    /// <param name="builder">The HTTP client builder.</param>
    /// <param name="name">The HTTP request header name.</param>
    /// <param name="value">The value provider, called on each send with the handler's service provider.</param>
    /// <returns>The builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">The builder, header name, or value provider is null.</exception>
    /// <exception cref="ArgumentException">The header name is empty or blank.</exception>
    /// <exception cref="FormatException">The header name is not a valid HTTP token.</exception>
    /// <exception cref="InvalidOperationException">The name belongs to a header that cannot be set on requests.</exception>
    /// <remarks>
    /// The handler scope is separate from application request scopes. Read ambient state or singletons from the value
    /// provider. Register after a retry handler to evaluate the value on each attempt, or before it to share one value.
    /// </remarks>
    public static IHttpClientBuilder AddOutgoingHeader(this IHttpClientBuilder builder, string name,
                                                       Func<IServiceProvider, string?> value)
    {
        ArgumentNullException.ThrowIfNull(builder);
        OutgoingHeaderHandler.ValidateName(name);
        ArgumentNullException.ThrowIfNull(value);

        return builder.AddHttpMessageHandler(provider => new OutgoingHeaderHandler(name, () => value(provider)));
    }
}
