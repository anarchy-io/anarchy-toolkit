using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.ApplicationLoadBalancerEvents;
using Microsoft.AspNetCore.WebUtilities;

namespace Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.System.Net.Http;

/// <summary>
/// Extensions on <see cref="HttpRequestMessage"/> that translate test requests into API Gateway HTTP API (payload 2.0)
/// and Application Load Balancer events.
/// </summary>
public static class LambdaTriggerHttpRequestMessageExtensions
{
    /// <param name="request">The request being extended.</param>
    extension(HttpRequestMessage request)
    {
        /// <summary>Converts the request into an HTTP API payload 2.0 event.</summary>
        /// <remarks>Relative URIs are made absolute against <c>http://localhost/</c>, as for the REST event.</remarks>
        /// <param name="cancellationToken">Cancels reading the content.</param>
        /// <returns>The event.</returns>
        public async Task<APIGatewayHttpApiV2ProxyRequest> ToApiGatewayHttpApiV2ProxyRequestAsync(
            CancellationToken cancellationToken = default)
        {
            var (path, query, rawQuery, headers, body) = await request.ReadPartsAsync(cancellationToken);

            return new APIGatewayHttpApiV2ProxyRequest
            {
                Version = "2.0",
                RouteKey = "$default",
                RawPath = path,
                RawQueryString = rawQuery,
                QueryStringParameters = query,
                Headers = headers.ToDictionary(h => h.Key.ToLowerInvariant(), h => h.Value),
                Body = body,
                IsBase64Encoded = false,
                RequestContext = new APIGatewayHttpApiV2ProxyRequest.ProxyRequestContext
                {
                    DomainName = request.RequestUri!.Host,
                    Stage = "$default",
                    Http = new APIGatewayHttpApiV2ProxyRequest.HttpDescription
                    {
                        Method = request.Method.Method,
                        Path = path,
                        Protocol = "HTTP/1.1",
                        SourceIp = "127.0.0.1"
                    }
                }
            };
        }

        /// <summary>Converts the request into an Application Load Balancer event (single-value headers).</summary>
        /// <param name="cancellationToken">Cancels reading the content.</param>
        /// <returns>The event.</returns>
        public async Task<ApplicationLoadBalancerRequest> ToApplicationLoadBalancerRequestAsync(
            CancellationToken cancellationToken = default)
        {
            var (path, query, _, headers, body) = await request.ReadPartsAsync(cancellationToken);

            return new ApplicationLoadBalancerRequest
            {
                HttpMethod = request.Method.Method,
                Path = path,
                QueryStringParameters = query,
                Headers = headers.ToDictionary(h => h.Key.ToLowerInvariant(), h => h.Value),
                Body = body,
                IsBase64Encoded = false,
                RequestContext = new ApplicationLoadBalancerRequest.ALBRequestContext
                {
                    Elb = new ApplicationLoadBalancerRequest.ElbInfo { TargetGroupArn = "arn:aws:elasticloadbalancing:test" }
                }
            };
        }

        private async Task<(string Path, Dictionary<string, string> Query, string RawQuery, Dictionary<string, string> Headers, string? Body)>
            ReadPartsAsync(CancellationToken cancellationToken)
        {
            if (!request.RequestUri!.IsAbsoluteUri)
            {
                request.RequestUri = new Uri("http://localhost/" + request.RequestUri.ToString().TrimStart('/'), UriKind.Absolute);
            }

            var query = QueryHelpers.ParseQuery(request.RequestUri.Query)
                .ToDictionary(kvp => kvp.Key, kvp => string.Join(",", kvp.Value.ToArray()));
            var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value));
            if (request.Content?.Headers != null)
            {
                foreach (var header in request.Content.Headers)
                {
                    headers[header.Key] = string.Join(",", header.Value);
                }
            }

            var body = request.Content != null ? await request.Content.ReadAsStringAsync(cancellationToken) : null;

            return (request.RequestUri.AbsolutePath, query, request.RequestUri.Query.TrimStart('?'), headers, body);
        }
    }
}
