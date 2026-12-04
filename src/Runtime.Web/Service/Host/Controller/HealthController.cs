using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Web.Presentation.Entity.Output.Health;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Controller;

/// <summary>
/// MVC action running the dependency health checks (<c>GET /health/services</c>).
/// </summary>
/// <remarks>
/// <para>Not discovered as a controller (<see cref="NonControllerAttribute"/>): the health endpoints are served by
/// <c>UseToolkitHealthEndpoints()</c> on every host, before routing, so this controller would never be reached at
/// the default path and would keep answering <c>/health/services</c> after <c>HealthEndpointOptions.ServicesPath</c>
/// changes. The type stays public for applications that call it directly; it ignores
/// <c>IHealthResponseWriter</c>.</para>
/// <para>Runs every <see cref="Anarchy.Toolkit.Core.Health.Checks.IHealthCheck"/> and returns a
/// <see cref="HealthCheckReportOutput"/>. Anonymous access is allowed.</para>
/// </remarks>
/// <param name="reports">The health reports to run.</param>
/// <param name="telemetry">Application telemetry used for logging and metrics.</param>
[NonController]
[Route("health")]
[Produces("application/json")]
public class HealthController(
    IEnumerable<IHealthCheck> reports,
    AppTelemetry telemetry) : ControllerBase
{
    /// <summary>Runs all registered health checks.</summary>
    /// <param name="cancellationToken">Token to cancel the checks.</param>
    /// <returns>
    /// <c>200 OK</c> with the report when all checks pass; <c>500</c> with the report when any check fails; or a
    /// <c>500</c> problem details response when running the checks throws.
    /// </returns>
    [Route("services")]
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(HealthCheckReportOutput), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HealthCheckReportOutput), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CheckServicesAsync(CancellationToken cancellationToken = default)
    {
        var caller = this.CalledFrom();
        var timer = Stopwatch.StartNew();

        try
        {
            var report = await HealthCheckReport.RunAsync(reports, cancellationToken);
            var response = HealthCheckReportOutput.FromDto(report);

            telemetry.RecordDuration(caller, timer.Elapsed,
                new KeyValuePair<string, object?>("success", response.Passed));

            return response.Passed
                ? Ok(response)
                : new ObjectResult(response) { StatusCode = StatusCodes.Status500InternalServerError };
        }
        catch (Exception ex)
        {
            telemetry.RecordDuration(caller, timer.Elapsed, new KeyValuePair<string, object?>("success", false));
            telemetry.Log(LogLevel.Error, caller, ex, "Failed to check health for registered services");
            return Problem(ex.Message);
        }
    }
}
