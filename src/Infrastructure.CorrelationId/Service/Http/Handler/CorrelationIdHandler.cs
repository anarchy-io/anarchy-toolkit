using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;

namespace Anarchy.Toolkit.Infrastructure.CorrelationId.Service.Http.Handler;

/// <summary>Propagates the ambient correlation context to outgoing HTTP requests.</summary>
/// <remarks>
/// Existing request headers take precedence. Null, empty and whitespace ambient values are not forwarded.
/// In <see cref="OutgoingAttemptIdBehavior.NewPerCall"/> mode an attempt id is generated even without an ambient
/// context. Headers added by this handler are removed when the inner pipeline completes.
/// Place this handler inside a retry handler to generate a new attempt id on each retry, or outside it to share one.
/// </remarks>
/// <param name="options">Correlation header names and outgoing attempt-id behavior.</param>
public sealed class CorrelationIdHandler(CorrelationIdOptions options) : DelegatingHandler
{
    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                                                                 CancellationToken cancellationToken)
    {
        var correlationId = CorrelationContext.CorrelationId;
        var attemptId = CorrelationContext.AttemptId;
        var correlationHeaderName = options.CorrelationIdHeaderName;
        var attemptHeaderName = options.AttemptIdHeaderName;
        var addedCorrelation = false;
        var addedAttempt = false;

        try
        {
            addedCorrelation = AddHeader(request, correlationHeaderName, correlationId);
            if (options.OutgoingAttemptId == OutgoingAttemptIdBehavior.NewPerCall)
            {
                attemptId = Guid.NewGuid().ToString();
            }

            addedAttempt = AddHeader(request, attemptHeaderName, attemptId);

            return await base.SendAsync(request, cancellationToken);
        }
        finally
        {
            if (addedCorrelation)
            {
                request.Headers.Remove(correlationHeaderName);
            }

            if (addedAttempt)
            {
                request.Headers.Remove(attemptHeaderName);
            }
        }
    }

    private static bool AddHeader(HttpRequestMessage request, string headerName, string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || request.Headers.Contains(headerName))
        {
            return false;
        }

        request.Headers.Add(headerName, value);
        return true;
    }
}
