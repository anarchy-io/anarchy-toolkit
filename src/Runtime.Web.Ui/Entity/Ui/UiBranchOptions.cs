namespace Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;

/// <summary>
/// Options of a toolkit UI served under a sub-path of a host (<c>MapToolkitUiBranch</c>). Every behavior is on by
/// default; set a flag to <see langword="false"/> to opt out.
/// </summary>
public sealed class UiBranchOptions
{
    /// <summary>
    /// Redirects the bare path (e.g. <c>/admin</c>) to its trailing-slash form (<c>/admin/</c>), so relative links
    /// and the <c>&lt;base href&gt;</c> resolve. <see langword="true"/> by default.
    /// </summary>
    public bool RedirectToTrailingSlash { get; set; } = true;

    /// <summary>
    /// Keeps the branch's endpoints out of the host's global route table, so they never match requests outside the
    /// branch. <see langword="true"/> by default.
    /// </summary>
    public bool IsolateRoutes { get; set; } = true;

    /// <summary>
    /// Maps the static assets (<c>MapToolkitUiStaticAssets</c>, which serves <c>_framework/blazor.web.js</c>) in the
    /// branch. <see langword="true"/> by default.
    /// </summary>
    public bool MapStaticAssets { get; set; } = true;

    /// <summary>
    /// Further static web assets manifest names to try when the host has none of its own, typically the assembly
    /// name of the package that ships the UI. Empty by default.
    /// </summary>
    public IReadOnlyList<string> FallbackStaticWebAssets { get; set; } = [];

    /// <summary>Maps further endpoints in the branch, before the Razor components. <see langword="null"/> by default.</summary>
    public Action<IEndpointRouteBuilder>? ConfigureEndpoints { get; set; }
}
