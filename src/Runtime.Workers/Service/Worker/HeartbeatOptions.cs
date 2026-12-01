using Anarchy.Toolkit.Core.Telemetry;

namespace Anarchy.Toolkit.Runtime.Workers.Service.Worker;

/// <summary>
/// Options of the heartbeat: how often <see cref="HeartbeatWorker"/> beats and the suffix of its counter.
/// </summary>
/// <remarks>
/// The counter is named <c>{class_name}.{method_name}.{MetricSuffix}</c> after the call site, so the worker's is
/// <c>heartbeat_worker.run_iteration_async.heartbeat</c>. Lambda jobs (<c>Anarchy.Toolkit.Runtime.Aws</c>) beat once
/// per invocation instead and ignore <see cref="Interval"/>.
/// </remarks>
public sealed record HeartbeatOptions
{
    /// <summary>The interval between beats. Defaults to 30 seconds.</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>The suffix of the heartbeat counter. Defaults to <see cref="MetricSuffixes.Heartbeat"/>.</summary>
    public string MetricSuffix { get; init; } = MetricSuffixes.Heartbeat;
}
