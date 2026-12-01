using Microsoft.OpenApi;

namespace Anarchy.Toolkit.Runtime.Web.Swagger.Entity;

/// <summary>
/// Options for the toolkit OpenAPI document, OAuth2 scheme and Swagger UI availability.
/// Configure with <c>services.Configure&lt;ToolkitSwaggerOptions&gt;(...)</c>.
/// </summary>
public sealed class ToolkitSwaggerOptions
{
    /// <summary>The document name used in its URL. Defaults to <c>spec</c>; use a single URL path segment.</summary>
    public string DocumentName { get; set; } = "spec";

    /// <summary>The OpenAPI document version. Defaults to <c>1.0.1</c>.</summary>
    public string DocumentVersion { get; set; } = "1.0.1";

    /// <summary>The OpenAPI license name. Defaults to <c>UNLICENSED</c>.</summary>
    public string LicenseName { get; set; } = "UNLICENSED";

    /// <summary>
    /// An alternative token URL for the default client-credentials flow. When null, the URL is derived from
    /// <c>AuthService.Host</c>; setting it also enables the scheme when auth settings are absent.
    /// </summary>
    public Uri? OAuthTokenUrl { get; set; }

    /// <summary>
    /// Explicit OAuth2 flows, replacing the default client-credentials flow and its scopes and token URL. When set,
    /// this also enables the scheme without auth settings. Configure URLs and scopes on the supplied flows.
    /// </summary>
    public OpenApiOAuthFlows? OAuthFlows { get; set; }

    /// <summary>
    /// Environment names in which Swagger UI is served, compared case-insensitively. Null serves it in every
    /// environment (the default); an empty collection disables it everywhere. The OpenAPI document is unaffected.
    /// </summary>
    public IReadOnlyCollection<string>? UiEnvironments { get; set; }
}
