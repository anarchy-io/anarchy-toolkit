using System.Diagnostics;
using MicrosoftHealthChecks = Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Anarchy.Toolkit.Core.Health.Checks;

/// <summary>
/// Runs a <c>Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck</c> (for example an open-source Redis or
/// DynamoDB check) as a toolkit <see cref="IHealthCheck"/>.
/// </summary>
/// <remarks>
/// <c>Healthy</c> and <c>Degraded</c> pass, <c>Unhealthy</c> fails with the check's exception, or an
/// <see cref="InvalidOperationException"/> carrying its description. An exception thrown by the check fails it;
/// caller-requested cancellation is rethrown. Register it with <c>AddMicrosoftHealthCheck&lt;T&gt;(name)</c>.
/// </remarks>
/// <param name="name">The name shown in the report.</param>
/// <param name="check">The Microsoft health check.</param>
/// <param name="timeout">Optional timeout passed to the check's registration.</param>
public sealed class MicrosoftHealthCheckAdapter(string name,
                                                MicrosoftHealthChecks.IHealthCheck check,
                                                TimeSpan? timeout = null) : IHealthCheck
{
    private readonly string _name = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A health check name is required.", nameof(name))
        : name;

    private readonly MicrosoftHealthChecks.IHealthCheck _check = check ?? throw new ArgumentNullException(nameof(check));

    /// <inheritdoc />
    /// <exception cref="OperationCanceledException">The check was cancelled through <paramref name="cancellationToken"/>.</exception>
    public async Task<HealthCheckOutcome> RunAsync(CancellationToken? cancellationToken = null)
    {
        var token = cancellationToken ?? CancellationToken.None;
        var context = new MicrosoftHealthChecks.HealthCheckContext
        {
            Registration = new MicrosoftHealthChecks.HealthCheckRegistration(_name, _check,
                MicrosoftHealthChecks.HealthStatus.Unhealthy, null, timeout)
        };
        var timer = Stopwatch.StartNew();

        try
        {
            var result = await _check.CheckHealthAsync(context, token);

            return result.Status == MicrosoftHealthChecks.HealthStatus.Unhealthy
                ? new HealthCheckOutcome(_name, HealthCheckResult.Failed, timer.Elapsed,
                    result.Exception ?? new InvalidOperationException(result.Description ?? $"{_name} is unhealthy."))
                : new HealthCheckOutcome(_name, HealthCheckResult.Passed, timer.Elapsed);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new HealthCheckOutcome(_name, HealthCheckResult.Failed, timer.Elapsed, exception);
        }
    }
}
