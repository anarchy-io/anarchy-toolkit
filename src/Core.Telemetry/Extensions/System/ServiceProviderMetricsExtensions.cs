namespace Anarchy.Toolkit.Core.Telemetry.Extensions.System;

/// <summary>Flushes the metrics buffered by the active recorder.</summary>
public static class ServiceProviderMetricsExtensions
{
    private static readonly CallSite FlushCallSite = new("MetricsFlush", "FlushMetricsAsync");

    /// <summary>
    /// Flushes the active metric recorder (<see cref="AppTelemetry.Metrics"/>, else the registered
    /// <see cref="IMetricRecorder"/>) when it is an <see cref="IFlushableMetricRecorder"/>. Never throws: a failed
    /// flush is logged as a warning.
    /// </summary>
    /// <remarks>
    /// Hosts that end before buffered metrics are sent (AWS Lambda invocations, process shutdown) call it; the toolkit's
    /// Lambda entry points call it after every invocation. A recorder decorator must forward
    /// <see cref="IFlushableMetricRecorder"/> for the flush to reach the recorder it wraps.
    /// </remarks>
    /// <param name="services">The services to resolve the recorder from.</param>
    /// <param name="cancellationToken">Cancellation for recorders that support it.</param>
    /// <returns>A task that completes when the flush ended or failed.</returns>
    public static async Task FlushMetricsAsync(this IServiceProvider services, CancellationToken? cancellationToken = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        AppTelemetry? telemetry = null;
        try
        {
            telemetry = services.GetService(typeof(AppTelemetry)) as AppTelemetry;
            var recorder = telemetry?.Metrics ?? services.GetService(typeof(IMetricRecorder)) as IMetricRecorder;
            if (recorder is IFlushableMetricRecorder flushable)
            {
                await flushable.FlushAsync(cancellationToken);
            }
        }
        catch (Exception exception)
        {
            try
            {
                telemetry?.LogWarning(FlushCallSite, exception, "Flushing the buffered metrics failed");
            }
            catch
            {
                // Telemetry itself is failing; a flush must never fail its caller.
            }
        }
    }
}
