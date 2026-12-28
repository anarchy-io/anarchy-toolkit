using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Endpoints;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Health.Service.Health;
using Anarchy.Toolkit.Core.Health.Status;
using Anarchy.Toolkit.Runtime.Workers.Entity.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Anarchy.Toolkit.Runtime.Workers.Service.Health;

/// <summary>
/// An API which runs the service health reports and gathers environment information, written by an
/// <see cref="IHealthResponseWriter"/> (by default <see cref="DefaultHealthResponseWriter"/>, whose report has the
/// same shape as the web hosts' <c>/health/services</c> response).
/// </summary>
/// <remarks>
/// Backs the health middlewares (see
/// <see cref="Anarchy.Toolkit.Runtime.Workers.Service.Health.Middleware.ApplicationHealthMiddlewareBase"/>). Registered
/// as transient by <c>AddApplicationHealthEndpoints</c> and resolved from a new scope per request, so scoped checks
/// get a fresh scope each time; or created with <see cref="WithCustomMetadata"/> /
/// <see cref="WithMetadataFromAssembly"/>.
/// </remarks>
public class ApplicationHealthApi
{
    internal IReadOnlyCollection<IHealthCheck> Reports { get; }
    internal ApplicationInformation ApplicationInformation { get; }

    /// <summary>The writer producing the endpoint bodies and status codes.</summary>
    public IHealthResponseWriter Writer { get; }

    /// <summary>The endpoint paths and detail settings.</summary>
    public HealthEndpointOptions Options { get; }

    /// <summary>
    /// The resolved <see cref="HealthEndpointOptions.ExposeDetails"/>: the configured value, else
    /// <see langword="true"/> locally and <see langword="false"/> remotely, else (no environment known)
    /// <see langword="true"/>.
    /// </summary>
    public bool ExposeDetails { get; }

    /// <summary>
    /// Create a new instance of <see cref="ApplicationHealthApi" /> with required services injected.
    /// </summary>
    /// <param name="reports">The service health reports to run.</param>
    /// <param name="applicationInformation">The application and build information.</param>
    /// <param name="writer">The response writer; <see cref="DefaultHealthResponseWriter"/> when omitted.</param>
    /// <param name="options">The endpoint options; defaults when omitted.</param>
    /// <param name="environment">The host environment deciding the default of <see cref="ExposeDetails"/>.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown if <paramref name="reports"/> or <paramref name="applicationInformation"/> is <see langword="null"/>.
    /// </exception>
    public ApplicationHealthApi(
        IEnumerable<IHealthCheck> reports,
        ApplicationInformation applicationInformation,
        IHealthResponseWriter? writer = null,
        IOptions<HealthEndpointOptions>? options = null,
        IHostEnvironment? environment = null
    )
    {
        Reports = (reports ?? throw new ArgumentNullException(nameof(reports))).ToArray();
        ApplicationInformation = applicationInformation
                                 ?? throw new ArgumentNullException(nameof(applicationInformation));
        Writer = writer ?? new DefaultHealthResponseWriter();
        Options = options?.Value ?? new HealthEndpointOptions();
        ExposeDetails = Options.ExposeDetails ?? environment?.IsLocal() ?? true;
    }

    /// <summary>
    /// Create a new instance of <see cref="ApplicationHealthApi" /> with a custom build metadata provider.
    /// </summary>
    /// <param name="reports">The service health reports to run.</param>
    /// <param name="buildMetadata">The build metadata provider.</param>
    /// <param name="applicationStartTime">The time the application started, used to compute up-time.</param>
    /// <returns>The new health API.</returns>
    public static ApplicationHealthApi WithCustomMetadata(
        IEnumerable<IHealthCheck> reports,
        IBuildMetadata buildMetadata,
        DateTimeOffset applicationStartTime
    )
    {
        var applicationInformation = ApplicationInformation.WithCustomMetadata(buildMetadata, applicationStartTime);

        return new ApplicationHealthApi(reports, applicationInformation);
    }

    /// <summary>
    /// Create a new instance of <see cref="ApplicationHealthApi" /> with build metadata from the provided assembly.
    /// </summary>
    /// <param name="reports">The service health reports to run.</param>
    /// <param name="assembly">The assembly containing the embedded build metadata.</param>
    /// <param name="applicationStartTime">The time the application started, used to compute up-time.</param>
    /// <returns>The new health API.</returns>
    public static ApplicationHealthApi WithMetadataFromAssembly(
        IEnumerable<IHealthCheck> reports,
        Assembly assembly,
        DateTimeOffset applicationStartTime
    )
    {
        var applicationInformation = ApplicationInformation.WithCustomMetadata(
            new BuildMetadataFromEmbeddedResource(assembly), applicationStartTime);

        return new ApplicationHealthApi(reports, applicationInformation);
    }

    /// <summary>
    /// Run all service health reports and aggregate their results.
    /// </summary>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>The aggregated health report.</returns>
    public Task<HealthCheckReport> GetHealthReportAsync(CancellationToken? cancellationToken = null) =>
        HealthCheckReport.RunAsync(Reports, cancellationToken);

    /// <summary>
    /// Produces the response of a health endpoint through <see cref="Writer"/>.
    /// </summary>
    /// <param name="endpoint">The endpoint to answer.</param>
    /// <param name="cancellationToken">The request's cancellation token.</param>
    /// <returns>The buffered response.</returns>
    public Task<HealthEndpointResponse> RespondAsync(HealthEndpoint endpoint, CancellationToken cancellationToken) =>
        HealthEndpointDispatcher.RespondAsync(endpoint, Writer, new HealthResponseContext(ExposeDetails, Options),
            () => Reports, () => ApplicationInformation, cancellationToken);

    /// <summary>
    /// Run all service health reports and return the body and status code chosen by <see cref="Writer"/>; the
    /// default writer answers OK when every test passed, InternalServerError otherwise.
    /// </summary>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>The report body and status code.</returns>
    public async Task<ApplicationHealthHttpResponse> GetHealthHttpResponseAsync(
        CancellationToken? cancellationToken = null)
    {
        var response = await RespondAsync(HealthEndpoint.Services, cancellationToken ?? CancellationToken.None);

        return new ApplicationHealthHttpResponse(
            content: Encoding.UTF8.GetString(response.Body),
            statusCode: (HttpStatusCode)response.StatusCode
        );
    }

    /// <summary>
    /// Run all service health reports and return their HTTP response. Use <see cref="GetHealthHttpResponseAsync"/>
    /// for the method name with the asynchronous suffix.
    /// </summary>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>The report body and status code.</returns>
    public Task<ApplicationHealthHttpResponse> GetHealthHttpResponse(CancellationToken? cancellationToken = null) =>
        GetHealthHttpResponseAsync(cancellationToken);

    /// <summary>
    /// Construct an overview of an application's environment and build process and return it formatted as JSON
    /// (<see cref="ApplicationStatusOutput"/>, the default writer's status contract).
    /// </summary>
    /// <remarks>
    /// Uses snake_case property names such as <c>artifact_id</c>, <c>version</c>, <c>git_sha1</c>, <c>up_since</c>,
    /// <c>up_duration</c> (seconds) and <c>machine_name</c>.
    /// </remarks>
    /// <returns>The application information as JSON.</returns>
    public string GetApplicationInformationAsJson() =>
        JsonSerializer.Serialize(ApplicationStatusOutput.FromInformation(ApplicationInformation));
}
