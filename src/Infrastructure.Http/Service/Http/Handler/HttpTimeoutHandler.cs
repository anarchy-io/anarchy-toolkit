using System.Net;
using System.Text;

namespace Anarchy.Toolkit.Infrastructure.Http.Service.Http.Handler;

/// <summary>
/// Delegating handler that converts explicitly reported inner timeouts into a synthetic
/// <see cref="HttpStatusCode.GatewayTimeout"/> (504) response with an empty JSON object (<c>{}</c>) body.
/// </summary>
/// <remarks>
/// Added automatically by
/// <see cref="Anarchy.Toolkit.Infrastructure.Http.Configuration.Common.HttpClientConfigurationBase{TClient}"/>.
/// An <see cref="OperationCanceledException"/> is converted only when its inner exception is a
/// <see cref="TimeoutException"/> and the incoming cancellation token is not canceled. Caller cancellation and
/// unrelated cancellations propagate. <see cref="HttpClient"/> supplies a token linked to its own timeout, caller
/// cancellation and pending-request cancellation, so its timeout cannot be distinguished here and propagates.
/// Response content buffering by <see cref="HttpClient"/> happens after the handler returns and is not intercepted.
/// </remarks>
public class HttpTimeoutHandler : DelegatingHandler
{
    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                                                                 CancellationToken cancellationToken)
    {
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested &&
                                                          exception.InnerException is TimeoutException)
        {
            return new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.GatewayTimeout,
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("{}"))
            };
        }
    }
}
