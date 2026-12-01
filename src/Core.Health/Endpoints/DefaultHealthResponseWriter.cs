using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Health.Status;
using System.Text;
using System.Text.Json;

namespace Anarchy.Toolkit.Core.Health.Endpoints;

/// <summary>
/// The toolkit's default health bodies and status codes, all <c>application/json</c>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Instance: <c>200</c> with <c>{"status":"healthy"}</c>.</item>
/// <item>Report: <c>200</c> when every check passed, <c>500</c> otherwise, with the <see cref="HealthCheckReport"/>
/// as JSON (<c>Passed</c>, <c>Duration</c>, <c>Tests</c> with <c>Name</c>, <c>Result</c>, <c>TestedAt</c>,
/// <c>Duration</c>, <c>Problem</c>). Without <see cref="HealthResponseContext.ExposeDetails"/> every
/// <c>Problem</c> is <see langword="null"/>; the outcome stays visible.</item>
/// <item>Status: <c>200</c> with <see cref="ApplicationStatusOutput"/> (snake_case).</item>
/// </list>
/// </remarks>
public class DefaultHealthResponseWriter : IHealthResponseWriter
{
    private static readonly byte[] InstanceBody = Encoding.UTF8.GetBytes("{\"status\":\"healthy\"}");

    /// <inheritdoc />
    public virtual string ContentType => "application/json";

    /// <inheritdoc />
    public virtual async Task<int> WriteInstanceAsync(Stream body,
                                                      HealthResponseContext context,
                                                      CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);

        await body.WriteAsync(InstanceBody, cancellationToken);

        return 200;
    }

    /// <inheritdoc />
    public virtual async Task<int> WriteReportAsync(Stream body,
                                                    HealthCheckReport report,
                                                    HealthResponseContext context,
                                                    CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(context);

        var visible = context.ExposeDetails
            ? report
            : report with { Tests = report.Tests.Select(test => test with { Problem = null }).ToArray() };

        await body.WriteAsync(Encoding.UTF8.GetBytes(visible.ToJson()), cancellationToken);

        return report.Passed ? 200 : 500;
    }

    /// <inheritdoc />
    public virtual async Task<int> WriteStatusAsync(Stream body,
                                                    ApplicationInformation information,
                                                    HealthResponseContext context,
                                                    CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(information);

        await JsonSerializer.SerializeAsync(body, ApplicationStatusOutput.FromInformation(information),
            cancellationToken: cancellationToken);

        return 200;
    }
}
