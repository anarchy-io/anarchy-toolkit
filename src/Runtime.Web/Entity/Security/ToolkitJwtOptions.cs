using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Anarchy.Toolkit.Runtime.Web.Entity.Security;

/// <summary>
/// Options of the toolkit JWT bearer authentication (<c>AddToolkitJwtAuthentication</c>,
/// <c>AddToolkitLocalAuthentication</c> and <c>AddToolkitAuthentication</c>).
/// </summary>
/// <remarks>Every default keeps the behaviour of <c>AddToolkitAuthentication</c> before these options existed.</remarks>
public sealed class ToolkitJwtOptions
{
    /// <summary>
    /// The authority whose metadata provides the signing keys and issuer. <c>AddToolkitAuthentication</c> sets it to
    /// <c>AuthService.Host</c>. HTTPS metadata is required only when it is an <c>https</c> URL.
    /// </summary>
    public string? Authority { get; set; }

    /// <summary>
    /// Extra accepted issuers, on top of the authority's own. Empty (the default) validates the authority's issuer only.
    /// </summary>
    public IList<string> ValidIssuers { get; set; } = [];

    /// <summary>Accepted audiences. Empty (the default) does not validate the audience.</summary>
    public IList<string> ValidAudiences { get; set; } = [];

    /// <summary>The authentication scheme name. Defaults to <see cref="JwtBearerDefaults.AuthenticationScheme"/>.</summary>
    public string SchemeName { get; set; } = JwtBearerDefaults.AuthenticationScheme;

    /// <summary>
    /// Whether tokens are read <b>without signature validation</b>. <see langword="null"/> (the default) lets
    /// <c>AddToolkitAuthentication</c> allow them in local environments only (<c>IsLocal()</c>); any other environment
    /// needs an explicit <see langword="true"/>. Never enable it on a host reachable by untrusted callers.
    /// </summary>
    public bool? AllowUnsignedTokens { get; set; }

    /// <summary>
    /// Adds handlers to the bearer events. They run after the toolkit's own logging handlers, so both run.
    /// </summary>
    public Action<JwtBearerEvents>? ConfigureEvents { get; set; }
}
