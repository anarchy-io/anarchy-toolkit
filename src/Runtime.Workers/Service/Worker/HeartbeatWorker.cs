using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Microsoft.Extensions.Logging;

namespace Anarchy.Toolkit.Runtime.Workers.Service.Worker;

/// <summary>
/// Worker that periodically logs a heartbeat message and increments the heartbeat counter
/// (<c>heartbeat_worker.run_iteration_async.heartbeat</c>, tagged <c>success</c>), proving the process is alive.
/// </summary>
/// <remarks>Register it with <c>AddHeartbeat</c> or <c>ModuleHeartbeat</c>, which add it once.</remarks>
/// <example>
/// <code language="csharp">
/// services.AddHeartbeat(_ => new HeartbeatOptions { Interval = TimeSpan.FromSeconds(60) });
/// </code>
/// </example>
public sealed class HeartbeatWorker : WorkerBase
{
    private readonly AppTelemetry _telemetry;
    private readonly string _metricSuffix;

    /// <summary>Creates the worker with the default metric suffix.</summary>
    /// <param name="telemetry">Application telemetry used for logs and metrics.</param>
    /// <param name="recurringIntervalInSeconds">Interval between heartbeats. Defaults to 30 seconds.</param>
    public HeartbeatWorker(AppTelemetry telemetry, double recurringIntervalInSeconds = 30)
        : this(telemetry, new HeartbeatOptions { Interval = TimeSpan.FromSeconds(recurringIntervalInSeconds) })
    {
    }

    /// <summary>Creates the worker from <paramref name="options"/>.</summary>
    /// <param name="telemetry">Application telemetry used for logs and metrics.</param>
    /// <param name="options">The interval and metric suffix.</param>
    public HeartbeatWorker(AppTelemetry telemetry, HeartbeatOptions options)
        : base(IntervalInSeconds(options), IntervalInSeconds(options))
    {
        _telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
        _metricSuffix = options.MetricSuffix;
    }

    /// <inheritdoc />
    protected override Task<bool> RunIterationAsync(CancellationToken stoppingToken)
    {
        var caller = this.CalledFrom();

        _telemetry.Log(LogLevel.Information, caller, null, "My heart is still beating...");
        _telemetry.IncrementCounter(caller, _metricSuffix, 1, new KeyValuePair<string, object?>("success", true));

        return Task.FromResult(true);
    }

    private static double IntervalInSeconds(HeartbeatOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Interval.TotalSeconds;
    }
}
