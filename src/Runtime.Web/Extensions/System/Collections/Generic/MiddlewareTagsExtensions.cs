namespace Anarchy.Toolkit.Runtime.Web.Extensions.System.Collections.Generic;

/// <summary>
/// HTTP-specific helpers for low-cardinality metric tags recorded by web middleware.
/// </summary>
/// <remarks>
/// Used by <see cref="Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware.LoggingMiddleware"/> to tag the request duration metric.
/// Controller and action names are read from the route pattern defaults of the matched <see cref="RouteEndpoint"/>;
/// when no route endpoint is matched the builder is returned unchanged.
/// </remarks>
public static class MiddlewareTagsExtensions
{
    private const string OtherMethod = "OTHER";

    private static readonly HashSet<string> StandardMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET", "HEAD", "POST", "PUT", "DELETE", "CONNECT", "OPTIONS", "TRACE", "PATCH"
    };

    /// <summary>
    /// Creates tags for an HTTP response: a success flag based on the status code and the textual status code.
    /// </summary>
    /// <param name="httpStatusCode">The HTTP response status code.</param>
    /// <returns>The initial metric tags.</returns>
    public static KeyValuePair<string, object?>[] FromStatusCode(int httpStatusCode) =>
        [new("success", httpStatusCode is >= 200 and < 300), new("status_code", httpStatusCode.ToString())];

    /// <summary>
    /// Creates tags for a request that ended with an exception: never successful, with the status code already sent
    /// or <c>500</c> when the response has not started.
    /// </summary>
    /// <param name="response">The HTTP response.</param>
    /// <returns>The initial metric tags.</returns>
    internal static KeyValuePair<string, object?>[] FromFailure(HttpResponse response)
    {
        var statusCode = response.HasStarted ? response.StatusCode : StatusCodes.Status500InternalServerError;
        return [new("success", false), new("status_code", statusCode.ToString())];
    }

    /// <summary>Adds the <c>controller</c> tag from the matched endpoint's route defaults, when available.</summary>
    /// <param name="tags">The current metric tags.</param>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>The tags with a controller name when one is available.</returns>
    public static KeyValuePair<string, object?>[] WithController(this KeyValuePair<string, object?>[] tags, HttpContext context)
    {
        var routeValues = ExtractRouteValues(context);
        return routeValues is not null && routeValues.TryGetValue("controller", out var controllerName)
            ? [.. tags, new("controller", controllerName?.ToString() ?? "")]
            : tags;
    }

    /// <summary>Adds the <c>controller_action</c> tag from the matched endpoint's route defaults, when available.</summary>
    /// <param name="tags">The current metric tags.</param>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>The tags with an action name when one is available.</returns>
    public static KeyValuePair<string, object?>[] WithAction(this KeyValuePair<string, object?>[] tags, HttpContext context)
    {
        var routeValues = ExtractRouteValues(context);
        return routeValues is not null && routeValues.TryGetValue("action", out var actionName)
            ? [.. tags, new("controller_action", actionName?.ToString() ?? "")]
            : tags;
    }

    /// <summary>
    /// Adds the <c>request_method</c> tag: one of the nine standard methods in upper case (e.g. <c>GET</c>), or
    /// <c>OTHER</c> for anything else, so clients cannot create new tag values.
    /// </summary>
    /// <param name="tags">The current metric tags.</param>
    /// <param name="httpRequest">The current HTTP request.</param>
    /// <returns>The tags with the request method.</returns>
    public static KeyValuePair<string, object?>[] WithRequestMethod(this KeyValuePair<string, object?>[] tags, HttpRequest httpRequest) =>
        [.. tags, new("request_method", StandardMethods.TryGetValue(httpRequest.Method, out var method) ? method : OtherMethod)];

    /// <summary>Adds the <c>cold_start</c> tag, unless the request did not match a controller action.</summary>
    /// <param name="tags">The current metric tags.</param>
    /// <param name="coldStart">Whether it was the first request to the action; <see langword="null"/> without an action.</param>
    /// <returns>The tags with the cold-start flag when there is one.</returns>
    internal static KeyValuePair<string, object?>[] WithColdStart(this KeyValuePair<string, object?>[] tags, bool? coldStart) =>
        coldStart is { } value ? [.. tags, new("cold_start", value)] : tags;

    /// <summary>Adds the <c>request_path</c> tag using the request's <see cref="HttpRequest.PathBase"/>.</summary>
    /// <remarks>Beware of metric cardinality when tagging paths.</remarks>
    /// <param name="tags">The current metric tags.</param>
    /// <param name="httpRequest">The current HTTP request.</param>
    /// <returns>The tags with the request path.</returns>
    public static KeyValuePair<string, object?>[] WithRequestPath(this KeyValuePair<string, object?>[] tags, HttpRequest httpRequest) =>
        [.. tags, new("request_path", httpRequest.PathBase.Value ?? "")];

    /// <summary>Finds the controller and action names of the matched endpoint.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <returns>The names, or <see langword="null"/> when the request did not match a controller action.</returns>
    internal static (string Controller, string Action)? FindControllerAction(HttpContext context)
    {
        var routeValues = ExtractRouteValues(context);
        return routeValues?.GetValueOrDefault("controller")?.ToString() is { } controller
               && routeValues.GetValueOrDefault("action")?.ToString() is { } action
            ? (controller, action)
            : null;
    }

    private static IReadOnlyDictionary<string, object?>? ExtractRouteValues(HttpContext context) =>
        (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.Defaults;
}
