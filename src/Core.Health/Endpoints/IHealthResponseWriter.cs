using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Health.Status;

namespace Anarchy.Toolkit.Core.Health.Endpoints;

/// <summary>
/// Writes the bodies of the toolkit health endpoints and decides their HTTP status codes.
/// </summary>
/// <remarks>
/// <para>Stream based, so it works on every host (web, container, Lambda, worker). The host buffers the body, then
/// sends the returned status code with <see cref="ContentType"/>. Register a replacement before the toolkit
/// modules, or with <c>Replace</c>: the default (<see cref="DefaultHealthResponseWriter"/>) is added with
/// <c>TryAdd</c>.</para>
/// <para><see cref="WriteReportAsync"/> always receives the full report: every check's name, outcome, duration,
/// timestamp and exception report, whatever <see cref="HealthResponseContext.ExposeDetails"/> says.</para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// public sealed class AlwaysOkWriter : IHealthResponseWriter
/// {
///     private readonly DefaultHealthResponseWriter _inner = new();
///     public string ContentType =&gt; _inner.ContentType;
///     public Task&lt;int&gt; WriteInstanceAsync(Stream body, HealthResponseContext context, CancellationToken ct) =&gt;
///         _inner.WriteInstanceAsync(body, context, ct);
///     public async Task&lt;int&gt; WriteReportAsync(Stream body, HealthCheckReport report, HealthResponseContext context, CancellationToken ct)
///     {
///         await _inner.WriteReportAsync(body, report, context, ct);
///         return 200; // the body tells whether the checks passed
///     }
///     public Task&lt;int&gt; WriteStatusAsync(Stream body, ApplicationInformation information, HealthResponseContext context, CancellationToken ct) =&gt;
///         _inner.WriteStatusAsync(body, information, context, ct);
/// }
/// </code>
/// </example>
public interface IHealthResponseWriter
{
    /// <summary>The content type of every body this writer produces, e.g. <c>application/json</c>.</summary>
    string ContentType { get; }

    /// <summary>Writes the liveness (<see cref="HealthEndpointOptions.InstancePath"/>) body.</summary>
    /// <param name="body">The stream to write to.</param>
    /// <param name="context">The request context.</param>
    /// <param name="cancellationToken">The request's cancellation token.</param>
    /// <returns>The HTTP status code to send.</returns>
    Task<int> WriteInstanceAsync(Stream body, HealthResponseContext context, CancellationToken cancellationToken);

    /// <summary>Writes the dependency report (<see cref="HealthEndpointOptions.ServicesPath"/>) body.</summary>
    /// <param name="body">The stream to write to.</param>
    /// <param name="report">The full report of every registered check.</param>
    /// <param name="context">The request context.</param>
    /// <param name="cancellationToken">The request's cancellation token.</param>
    /// <returns>The HTTP status code to send.</returns>
    Task<int> WriteReportAsync(Stream body,
                               HealthCheckReport report,
                               HealthResponseContext context,
                               CancellationToken cancellationToken);

    /// <summary>Writes the application status (<see cref="HealthEndpointOptions.StatusPath"/>) body.</summary>
    /// <param name="body">The stream to write to.</param>
    /// <param name="information">Build metadata, up-time and versions.</param>
    /// <param name="context">The request context.</param>
    /// <param name="cancellationToken">The request's cancellation token.</param>
    /// <returns>The HTTP status code to send.</returns>
    Task<int> WriteStatusAsync(Stream body,
                               ApplicationInformation information,
                               HealthResponseContext context,
                               CancellationToken cancellationToken);
}
