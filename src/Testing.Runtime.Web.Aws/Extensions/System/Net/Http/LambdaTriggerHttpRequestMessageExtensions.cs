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
        public Task<APIGatewayHttpApiV2ProxyRequest> ToApiGatewayHttpApiV2ProxyRequestAsync(
            CancellationToken cancellationToken = default) =>
            request.ToApiGatewayHttpApiV2ProxyRequestAsync(preservePayload: false, cancellationToken);

        internal async Task<APIGatewayHttpApiV2ProxyRequest> ToApiGatewayHttpApiV2ProxyRequestAsync(
            bool preservePayload,
            CancellationToken cancellationToken)
        {
            var (domainName, path, query, rawQuery, headers, body, isBase64Encoded) =
                await request.ReadPartsAsync(preservePayload, cancellationToken);

            return new APIGatewayHttpApiV2ProxyRequest
            {
                Version = "2.0",
                RouteKey = "$default",
                RawPath = path,
                RawQueryString = rawQuery,
                QueryStringParameters = query,
                Headers = headers.ToDictionary(h => h.Key.ToLowerInvariant(), h => h.Value),
                Body = body,
                IsBase64Encoded = isBase64Encoded,
                RequestContext = new APIGatewayHttpApiV2ProxyRequest.ProxyRequestContext
                {
                    DomainName = domainName,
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
        public Task<ApplicationLoadBalancerRequest> ToApplicationLoadBalancerRequestAsync(
            CancellationToken cancellationToken = default) =>
            request.ToApplicationLoadBalancerRequestAsync(preservePayload: false, cancellationToken);

        internal async Task<ApplicationLoadBalancerRequest> ToApplicationLoadBalancerRequestAsync(
            bool preservePayload,
            CancellationToken cancellationToken)
        {
            var (_, path, query, _, headers, body, isBase64Encoded) =
                await request.ReadPartsAsync(preservePayload, cancellationToken);

            return new ApplicationLoadBalancerRequest
            {
                HttpMethod = request.Method.Method,
                Path = path,
                QueryStringParameters = query,
                Headers = headers.ToDictionary(h => h.Key.ToLowerInvariant(), h => h.Value),
                Body = body,
                IsBase64Encoded = isBase64Encoded,
                RequestContext = new ApplicationLoadBalancerRequest.ALBRequestContext
                {
                    Elb = new ApplicationLoadBalancerRequest.ElbInfo { TargetGroupArn = "arn:aws:elasticloadbalancing:test" }
                }
            };
        }

        private async Task<(string DomainName, string Path, Dictionary<string, string> Query, string RawQuery,
                Dictionary<string, string> Headers, string? Body, bool IsBase64Encoded)>
            ReadPartsAsync(bool preservePayload, CancellationToken cancellationToken)
        {
            var requestUri = request.RequestUri!;
            if (!requestUri.IsAbsoluteUri)
            {
                requestUri = new Uri("http://localhost/" + requestUri.ToString().TrimStart('/'), UriKind.Absolute);
                if (!preservePayload)
                {
                    request.RequestUri = requestUri;
                }
            }

            var query = QueryHelpers.ParseQuery(requestUri.Query)
                .ToDictionary(kvp => kvp.Key, kvp => string.Join(",", kvp.Value.ToArray()));
            var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value));
            if (request.Content?.Headers != null)
            {
                foreach (var header in request.Content.Headers)
                {
                    headers[header.Key] = string.Join(",", header.Value);
                }
            }

            var (body, isBase64Encoded) = preservePayload
                ? await ApiGatewayHttpRequestMessageExtensions.ReadBodyAsync(request.Content, cancellationToken)
                : (request.Content != null ? await request.Content.ReadAsStringAsync(cancellationToken) : null, false);

            return (requestUri.Host, requestUri.AbsolutePath, query, requestUri.Query.TrimStart('?'), headers, body,
                isBase64Encoded);
        }
    }
}
