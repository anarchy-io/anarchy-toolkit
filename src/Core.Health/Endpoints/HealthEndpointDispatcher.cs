using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Health.Status;

namespace Anarchy.Toolkit.Core.Health.Endpoints;

/// <summary>
/// Host-independent dispatch of the health endpoints: matches a path against <see cref="HealthEndpointOptions"/>
/// and asks an <see cref="IHealthResponseWriter"/> for the buffered response.
/// </summary>
/// <remarks>Used by the web and worker middlewares; a custom host can use it the same way.</remarks>
public static class HealthEndpointDispatcher
{
    /// <summary>Finds the endpoint served at <paramref name="path"/>, comparing case-insensitively.</summary>
    /// <param name="options">The endpoint paths.</param>
    /// <param name="path">The request path.</param>
    /// <returns>The endpoint, or <see langword="null"/> when the path is not a health path.</returns>
    public static HealthEndpoint? Match(HealthEndpointOptions options, string? path)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        if (string.Equals(path, options.InstancePath, StringComparison.OrdinalIgnoreCase))
        {
            return HealthEndpoint.Instance;
        }

        if (string.Equals(path, options.ServicesPath, StringComparison.OrdinalIgnoreCase))
        {
            return HealthEndpoint.Services;
        }

        if (string.Equals(path, options.StatusPath, StringComparison.OrdinalIgnoreCase))
        {
            return HealthEndpoint.Status;
        }

        return null;
    }

    /// <summary>Produces the response of <paramref name="endpoint"/>.</summary>
    /// <param name="endpoint">The endpoint to answer.</param>
    /// <param name="writer">The response writer.</param>
    /// <param name="context">The request context.</param>
    /// <param name="checks">
    /// Supplies the checks to run, called only for <see cref="HealthEndpoint.Services"/>; resolve them from the
    /// request's scope.
    /// </param>
    /// <param name="information">Supplies the application information, called only for <see cref="HealthEndpoint.Status"/>.</param>
    /// <param name="cancellationToken">The request's cancellation token.</param>
    /// <returns>The buffered response.</returns>
    public static async Task<HealthEndpointResponse> RespondAsync(HealthEndpoint endpoint,
                                                                  IHealthResponseWriter writer,
                                                                  HealthResponseContext context,
                                                                  Func<IEnumerable<IHealthCheck>> checks,
                                                                  Func<ApplicationInformation> information,
                                                                  CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(checks);
        ArgumentNullException.ThrowIfNull(information);

        using var body = new MemoryStream();
        var statusCode = endpoint switch
        {
            HealthEndpoint.Instance => await writer.WriteInstanceAsync(body, context, cancellationToken),
            HealthEndpoint.Services => await writer.WriteReportAsync(body,
                await HealthCheckReport.RunAsync(checks(), cancellationToken), context, cancellationToken),
            HealthEndpoint.Status => await writer.WriteStatusAsync(body, information(), context, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null)
        };

        return new HealthEndpointResponse(statusCode, writer.ContentType, body.ToArray());
    }
}
