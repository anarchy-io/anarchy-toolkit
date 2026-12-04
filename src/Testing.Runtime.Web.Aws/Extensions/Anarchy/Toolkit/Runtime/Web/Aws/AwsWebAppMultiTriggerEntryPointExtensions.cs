using Amazon.Lambda.TestUtilities;
using Anarchy.Toolkit.Core.Exceptions;
using Anarchy.Toolkit.Runtime.Web.Aws;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.System.Net.Http;

namespace Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.Anarchy.Toolkit.Runtime.Web.Aws;

/// <summary>A Lambda response, whatever the trigger.</summary>
/// <param name="StatusCode">The status code; <c>0</c> when the response was streamed.</param>
/// <param name="Body">The body; <see langword="null"/> when the response was streamed.</param>
/// <param name="Headers">The single-value headers.</param>
public sealed record LambdaHttpResponse(int StatusCode, string? Body, IReadOnlyDictionary<string, string> Headers);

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
        CancellationToken cancellationToken = default) where TStartup : class, IWebAppStartup
    {
        ArgumentNullException.ThrowIfNull(entryPoint);
        ArgumentNullException.ThrowIfNull(request);
        var context = new TestLambdaContext();

        switch (trigger)
        {
            case LambdaTrigger.RestApi:
                var rest = await entryPoint.RestApiHandlerAsync(await request.ToApiGatewayProxyRequestAsync(cancellationToken), context);
                return rest is null ? Streamed : new LambdaHttpResponse(rest.StatusCode, rest.Body, Merge(rest.Headers, rest.MultiValueHeaders));
            case LambdaTrigger.HttpApiV2:
                var v2 = await entryPoint.HttpApiV2HandlerAsync(await request.ToApiGatewayHttpApiV2ProxyRequestAsync(cancellationToken), context);
                return v2 is null ? Streamed : new LambdaHttpResponse(v2.StatusCode, v2.Body, Merge(v2.Headers, null));
            case LambdaTrigger.ApplicationLoadBalancer:
                var alb = await entryPoint.AlbHandlerAsync(await request.ToApplicationLoadBalancerRequestAsync(cancellationToken), context);
                return alb is null ? Streamed : new LambdaHttpResponse(alb.StatusCode, alb.Body, Merge(alb.Headers, alb.MultiValueHeaders));
            default:
                throw new UndefinedEnumValueException(nameof(trigger), trigger);
        }
    }

    private static readonly LambdaHttpResponse Streamed = new(0, null, new Dictionary<string, string>());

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
