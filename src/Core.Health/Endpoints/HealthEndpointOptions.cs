namespace Anarchy.Toolkit.Core.Health.Endpoints;

/// <summary>
/// The paths of the toolkit health endpoints and how much the default writer reveals.
/// </summary>
/// <remarks>
/// Read by the web hosts' <c>UseToolkitHealthEndpoints()</c> middleware and by the worker health endpoints
/// (self-hosted or in-process). Configure it with <c>services.Configure&lt;HealthEndpointOptions&gt;(...)</c> or
/// <c>AddToolkitHealthEndpoints(options =&gt; ...)</c>. Paths compare case-insensitively, as ASP.NET Core paths do.
/// </remarks>
/// <example>
/// <code language="csharp">
/// services.AddToolkitHealthEndpoints(options =&gt; options.ServicesPath = "/health/service");
/// </code>
/// </example>
public sealed class HealthEndpointOptions
{
    /// <summary>Liveness path; the default writer answers <c>200</c> with <c>{"status":"healthy"}</c>.</summary>
    public string InstancePath { get; set; } = "/health/instance";

    /// <summary>
    /// Dependency path: runs every registered <see cref="Checks.IHealthCheck"/>; the default writer answers
    /// <c>200</c>, or <c>500</c> when a check fails, with the report.
    /// </summary>
    public string ServicesPath { get; set; } = "/health/services";

    /// <summary>Application status path: build metadata, up-time and versions.</summary>
    public string StatusPath { get; set; } = "/health/status";

    /// <summary>
    /// Whether the default writer puts exception text (messages, inner messages and their sources) in the
    /// <see cref="ServicesPath"/> body. <see langword="null"/> (the default) means on in local environments and off
    /// in deployed ones.
    /// </summary>
    /// <remarks>
    /// It never strips per-check results: a writer always receives every check's name, outcome, duration, timestamp
    /// and exception report, and may read <see cref="HealthResponseContext.ExposeDetails"/> to honour it.
    /// </remarks>
    public bool? ExposeDetails { get; set; }
}
