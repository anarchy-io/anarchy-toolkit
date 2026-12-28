using Amazon.Lambda.APIGatewayEvents;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;

namespace Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.System.Net.Http;

/// <summary>
/// Extensions on <see cref="HttpRequestMessage"/> that translate test requests into Lambda
/// <see cref="APIGatewayProxyRequest"/> events.
/// </summary>
public static class ApiGatewayHttpRequestMessageExtensions
{
    /// <param name="request">The request being extended.</param>
    extension(HttpRequestMessage request)
    {
        /// <summary>
        /// Converts the request into an <see cref="APIGatewayProxyRequest"/> suitable for invoking a Lambda handler directly.
        /// </summary>
        /// <remarks>
        /// Relative request URIs are made absolute against <c>http://localhost/</c> (the request's
        /// <see cref="HttpRequestMessage.RequestUri"/> is mutated). Query parameters and headers (including content headers)
        /// with multiple values are joined with commas. The body is read as a string and
        /// <see cref="APIGatewayProxyRequest.IsBase64Encoded"/> is always <see langword="false"/>.
        /// The <see cref="HttpRequestMessage.RequestUri"/> must not be <see langword="null"/>.
        /// </remarks>
        /// <param name="cancellationToken">Token used to cancel reading the request content.</param>
        /// <returns>The equivalent API Gateway proxy request.</returns>
        public Task<APIGatewayProxyRequest> ToApiGatewayProxyRequestAsync(
            CancellationToken cancellationToken = default) =>
            ToProxyRequestAsync(request, preservePayload: false, cancellationToken);
    }

    /// <summary>With <paramref name="preservePayload"/>, the request is not mutated and the body bytes are kept.</summary>
    internal static async Task<APIGatewayProxyRequest> ToProxyRequestAsync(
        HttpRequestMessage request,
        bool preservePayload,
        CancellationToken cancellationToken)
    {
        var requestUri = request.RequestUri!;
        if (!requestUri.IsAbsoluteUri)
        {
            // Ensure absolute URI for Lambda request conversion
            // Otherwise, APIGatewayProxyRequest conversion may fail
            // to parse query and header parameters or calculating absolute path below
            requestUri =
                new Uri("http://localhost/" + requestUri.ToString()
                    .TrimStart('/'), UriKind.Absolute);
            if (!preservePayload)
            {
                request.RequestUri = requestUri;
            }
        }

        // Parse query string using QueryHelpers
        var queryDict = QueryHelpers.ParseQuery(requestUri.Query)
            .ToDictionary(kvp => kvp.Key, kvp => string.Join(",", kvp.Value.ToArray()));

        // Merge headers + content headers
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value));
        if (request.Content?.Headers != null)
        {
            foreach (var header in request.Content.Headers)
            {
                headers[header.Key] = string.Join(",", header.Value);
            }
        }

        var (body, isBase64Encoded) = preservePayload
            ? await ReadBodyAsync(request.Content, cancellationToken)
            : (request.Content != null ? await request.Content.ReadAsStringAsync(cancellationToken) : null, false);

        return new APIGatewayProxyRequest
        {
            HttpMethod = request.Method.Method,
            Path = requestUri.AbsolutePath,
            QueryStringParameters = queryDict,
            Headers = headers,
            Body = body,
            IsBase64Encoded = isBase64Encoded,
            // A domain name, as API Gateway always sends one, so the Lambda host builds the request URL from it.
            RequestContext = new APIGatewayProxyRequest.ProxyRequestContext
            {
                DomainName = requestUri.Host,
                Stage = "test",
                HttpMethod = request.Method.Method,
                Path = requestUri.AbsolutePath
            }
        };
    }

    internal static async Task<(string? Body, bool IsBase64Encoded)> ReadBodyAsync(
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        if (content is null)
        {
            return (null, false);
        }

        var bytes = await content.ReadAsByteArrayAsync(cancellationToken);
        var charset = content.Headers.ContentType?.CharSet?.Trim('"');
        if (charset is not null &&
            !charset.Equals("utf-8", StringComparison.OrdinalIgnoreCase) &&
            !charset.Equals("utf8", StringComparison.OrdinalIgnoreCase))
        {
            return (Convert.ToBase64String(bytes), true);
        }

        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        try
        {
            return (encoding.GetString(bytes), false);
        }
        catch (DecoderFallbackException)
        {
            return (Convert.ToBase64String(bytes), true);
        }
    }
}
