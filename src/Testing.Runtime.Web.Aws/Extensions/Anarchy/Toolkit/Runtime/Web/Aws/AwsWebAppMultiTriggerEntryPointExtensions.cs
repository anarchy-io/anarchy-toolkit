using Amazon.Lambda.TestUtilities;
using Anarchy.Toolkit.Core.Exceptions;
using Anarchy.Toolkit.Runtime.Web.Aws;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.System.Net.Http;
using System.Text;

namespace Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.Anarchy.Toolkit.Runtime.Web.Aws;

/// <summary>A Lambda response, whatever the trigger.</summary>
/// <param name="StatusCode">The status code; <c>0</c> when the response was streamed.</param>
/// <param name="Body">The body; <see langword="null"/> when the response was streamed.</param>
/// <param name="Headers">The single-value headers.</param>
public sealed record LambdaHttpResponse(int StatusCode, string? Body, IReadOnlyDictionary<string, string> Headers);

/// <summary>A Lambda response that keeps the header values, cookies and body encoding of the trigger's response.</summary>
/// <param name="Response">
/// The same response as returned by <c>InvokeAsync</c>: its body is the raw body, still base64 encoded when
/// <paramref name="IsBase64Encoded"/> is <see langword="true"/>.
/// </param>
/// <param name="MultiValueHeaders">
/// The header values, in the order of the Lambda response, with case-insensitive names. Values that the Lambda adapter
/// already joined into one string (HTTP API 2.0 and single-value Application Load Balancer headers) stay joined.
/// </param>
/// <param name="Cookies">
/// The HTTP API payload 2.0 <c>cookies</c>, in order. Other triggers keep the <c>Set-Cookie</c> values their adapter
/// actually emitted in <paramref name="MultiValueHeaders"/>.
/// </param>
/// <param name="IsBase64Encoded">Whether the raw body is base64 encoded.</param>
public sealed record EnrichedLambdaHttpResponse(
    LambdaHttpResponse Response,
    IReadOnlyDictionary<string, IReadOnlyList<string>> MultiValueHeaders,
    IReadOnlyList<string> Cookies,
    bool IsBase64Encoded)
{
    /// <summary>Gets the body as bytes, decoding base64 or encoding text as UTF-8.</summary>
    /// <returns>The bytes; <see langword="null"/> when there is no body, as for a streamed response.</returns>
    public byte[]? GetBodyBytes() =>
        Response.Body is not { } body ? null :
        IsBase64Encoded ? Convert.FromBase64String(body) : Encoding.UTF8.GetBytes(body);
}

/// <summary>Invokes <see cref="AwsWebAppMultiTriggerEntryPointBase{T}"/> handlers with test requests.</summary>
public static class AwsWebAppMultiTriggerEntryPointExtensions
{
    /// <summary>
    /// Converts <paramref name="request"/> into the event of <paramref name="trigger"/>, invokes that trigger's handler
    /// with a <see cref="TestLambdaContext"/> and returns the response.
    /// </summary>
    /// <typeparam name="TStartup">The startup type.</typeparam>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="request">The request.</param>
    /// <param name="trigger">The trigger to simulate.</param>
    /// <param name="cancellationToken">Cancels reading the request content.</param>
    /// <returns>The response.</returns>
    public static async Task<LambdaHttpResponse> InvokeAsync<TStartup>(
        this AwsWebAppMultiTriggerEntryPointBase<TStartup> entryPoint,
        HttpRequestMessage request,
        LambdaTrigger trigger,
        CancellationToken cancellationToken = default) where TStartup : class, IWebAppStartup =>
        (await entryPoint.InvokeCoreAsync(request, trigger, preservePayload: false, cancellationToken)).Response;

    /// <summary>
    /// Like <c>InvokeAsync</c>, but also returns the multi-value headers, cookies and body encoding of the response.
    /// </summary>
    /// <remarks>
    /// Unlike <c>InvokeAsync</c>, the request is not mutated and a body that is not UTF-8 text is sent base64 encoded.
    /// </remarks>
    /// <typeparam name="TStartup">The startup type.</typeparam>
    /// <param name="entryPoint">The entry point.</param>
    /// <param name="request">The request.</param>
    /// <param name="trigger">The trigger to simulate.</param>
    /// <param name="cancellationToken">Cancels reading the request content.</param>
    /// <returns>The response.</returns>
    public static Task<EnrichedLambdaHttpResponse> InvokeEnrichedAsync<TStartup>(
        this AwsWebAppMultiTriggerEntryPointBase<TStartup> entryPoint,
        HttpRequestMessage request,
        LambdaTrigger trigger,
        CancellationToken cancellationToken = default) where TStartup : class, IWebAppStartup =>
        entryPoint.InvokeCoreAsync(request, trigger, preservePayload: true, cancellationToken);

    private static async Task<EnrichedLambdaHttpResponse> InvokeCoreAsync<TStartup>(
        this AwsWebAppMultiTriggerEntryPointBase<TStartup> entryPoint,
        HttpRequestMessage request,
        LambdaTrigger trigger,
        bool preservePayload,
        CancellationToken cancellationToken) where TStartup : class, IWebAppStartup
    {
        ArgumentNullException.ThrowIfNull(entryPoint);
        ArgumentNullException.ThrowIfNull(request);
        var context = new TestLambdaContext();

        switch (trigger)
        {
            case LambdaTrigger.RestApi:
                var rest = await entryPoint.RestApiHandlerAsync(await ApiGatewayHttpRequestMessageExtensions.ToProxyRequestAsync(request, preservePayload, cancellationToken), context);
                return rest is null
                    ? Streamed
                    : Enrich(rest.StatusCode, rest.Body, rest.Headers, rest.MultiValueHeaders, null, rest.IsBase64Encoded);
            case LambdaTrigger.HttpApiV2:
                var v2 = await entryPoint.HttpApiV2HandlerAsync(await request.ToApiGatewayHttpApiV2ProxyRequestAsync(preservePayload, cancellationToken), context);
                return v2 is null
                    ? Streamed
                    : Enrich(v2.StatusCode, v2.Body, v2.Headers, null, v2.Cookies, v2.IsBase64Encoded);
            case LambdaTrigger.ApplicationLoadBalancer:
                var alb = await entryPoint.AlbHandlerAsync(await request.ToApplicationLoadBalancerRequestAsync(preservePayload, cancellationToken), context);
                return alb is null
                    ? Streamed
                    : Enrich(alb.StatusCode, alb.Body, alb.Headers, alb.MultiValueHeaders, null, alb.IsBase64Encoded);
            default:
                throw new UndefinedEnumValueException(nameof(trigger), trigger);
        }
    }

    private static EnrichedLambdaHttpResponse Streamed => new(
        new LambdaHttpResponse(0, null, new Dictionary<string, string>()),
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase), [], false);

    private static EnrichedLambdaHttpResponse Enrich(int statusCode, string? body, IDictionary<string, string>? headers,
                                                     IDictionary<string, IList<string>>? multiValueHeaders,
                                                     string[]? cookies, bool isBase64Encoded) =>
        new(new LambdaHttpResponse(statusCode, body, Merge(headers, multiValueHeaders)),
            Collect(headers, multiValueHeaders), cookies ?? [], isBase64Encoded);

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Collect(
        IDictionary<string, string>? headers,
        IDictionary<string, IList<string>>? multiValueHeaders)
    {
        var collected = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, values) in multiValueHeaders ?? new Dictionary<string, IList<string>>())
        {
            ValuesOf(key).AddRange(values);
        }

        // As API Gateway does, a single-value header repeating a multi-value entry is not added twice.
        foreach (var (key, value) in headers ?? new Dictionary<string, string>())
        {
            if (multiValueHeaders?.Any(header => header.Key.Equals(key, StringComparison.OrdinalIgnoreCase) &&
                                                 header.Value.Contains(value)) is not true)
            {
                ValuesOf(key).Add(value);
            }
        }

        return collected.ToDictionary(header => header.Key, header => (IReadOnlyList<string>)header.Value,
            StringComparer.OrdinalIgnoreCase);

        List<string> ValuesOf(string key)
        {
            if (!collected.TryGetValue(key, out var values))
            {
                collected[key] = values = [];
            }

            return values;
        }
    }

    private static IReadOnlyDictionary<string, string> Merge(IDictionary<string, string>? headers,
                                                             IDictionary<string, IList<string>>? multiValueHeaders)
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, values) in multiValueHeaders ?? new Dictionary<string, IList<string>>())
        {
            merged[key] = string.Join(",", values);
        }

        foreach (var (key, value) in headers ?? new Dictionary<string, string>())
        {
            merged[key] = value;
        }

        return merged;
    }
}
