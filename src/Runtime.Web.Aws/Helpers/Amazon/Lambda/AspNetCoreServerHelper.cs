using Microsoft.AspNetCore.Http.Features;

namespace Anarchy.Toolkit.Runtime.Web.Aws.Helpers.Amazon.Lambda;

/// <summary>Helpers for hosting ASP.NET Core in AWS Lambda through <c>Amazon.Lambda.AspNetCoreServer</c>.</summary>
public static class AspNetCoreServerHelper
{
    /// <summary>
    /// Removes a leading path prefix (e.g. an API Gateway stage name) from the request path, case-insensitively.
    /// </summary>
    /// <remarks>
    /// The prefix is normalized to <c>/{prefix}</c>. Matching is textual: <c>/dev</c> matches <c>/devices</c>.
    /// Use <see cref="StripLeadingStagePrefix"/> when the prefix must end at a path-segment boundary.
    /// </remarks>
    /// <param name="aspNetRequestFeature">The request feature whose <see cref="IHttpRequestFeature.Path"/> is modified.</param>
    /// <param name="prefix">The prefix to strip, with or without slashes.</param>
    public static void StripLeadingPathPrefix(
        IHttpRequestFeature aspNetRequestFeature,
        string prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix))
        {
            return;
        }

        prefix = "/" + prefix.Trim('/');
        var path = aspNetRequestFeature.Path;
        if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            var remaining = path[prefix.Length..];
            aspNetRequestFeature.Path = string.IsNullOrWhiteSpace(remaining) ? "/" : remaining;
        }
    }

    /// <summary>Removes a leading API Gateway stage prefix ending at a path-segment boundary, case-insensitively.</summary>
    /// <remarks>
    /// For example, <c>dev</c> matches <c>/dev/orders</c> but not <c>/devices</c>. An empty result becomes <c>/</c>.
    /// A blank prefix or one containing only slashes leaves the path unchanged.
    /// </remarks>
    /// <param name="aspNetRequestFeature">The request feature whose <see cref="IHttpRequestFeature.Path"/> is modified.</param>
    /// <param name="prefix">The stage prefix to strip, with or without slashes.</param>
    public static void StripLeadingStagePrefix(
        IHttpRequestFeature aspNetRequestFeature,
        string prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix))
        {
            return;
        }

        prefix = "/" + prefix.Trim('/');

        var path = aspNetRequestFeature.Path;
        if (prefix.Length == 1 || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            (path.Length > prefix.Length && path[prefix.Length] != '/'))
        {
            return;
        }

        aspNetRequestFeature.Path = path.Length == prefix.Length ? "/" : path[prefix.Length..];
    }
}
