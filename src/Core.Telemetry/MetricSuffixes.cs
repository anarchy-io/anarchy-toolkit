namespace Anarchy.Toolkit.Core.Telemetry;

/// <summary>
/// The standard metric name suffixes. Combined with a <see cref="CallSite"/> they give names such as
/// <c>order_service.process_async.execution_time</c>.
/// </summary>
public static class MetricSuffixes
{
    /// <summary>Duration of an operation, in seconds: <c>execution_time</c>.</summary>
    public const string ExecutionTime = "execution_time";

    /// <summary>JIT compilation time spent in the process during an operation, in seconds: <c>jit_time</c>.</summary>
    public const string JitTime = "jit_time";

    /// <summary>Number of executions of an operation: <c>execution_count</c>.</summary>
    public const string ExecutionCount = "execution_count";

    /// <summary>Failures that ended an operation: <c>failed</c>.</summary>
    public const string Failed = "failed";

    /// <summary>Failed attempts that were retried: <c>failed.action</c>.</summary>
    public const string FailedAction = "failed.action";

    /// <summary>Liveness pings: <c>health.ping</c>.</summary>
    public const string HealthPing = "health.ping";

    /// <summary>Process heartbeats: <c>heartbeat</c>.</summary>
    public const string Heartbeat = "heartbeat";

    /// <summary>
    /// The service key under which an enabled heartbeat registers its metric suffix as a keyed <see cref="string"/>,
    /// so hosts in other packages (e.g. Lambda jobs) can tell whether to record per-invocation beats.
    /// </summary>
    public const string HeartbeatServiceKey = "Anarchy.Toolkit.Heartbeat.MetricSuffix";

    /// <summary>Items no handler was found for: <c>no_handlers</c>.</summary>
    public const string NoHandlers = "no_handlers";

    /// <summary>Duration of a query alone, without acquiring its connection, in seconds: <c>query_time</c>.</summary>
    public const string QueryTime = "query_time";

    /// <summary>Retries of an operation: <c>retry</c>.</summary>
    public const string Retry = "retry";

    /// <summary>Connections requested from a pool: <c>connect</c>.</summary>
    public const string Connect = "connect";

    /// <summary>Connections given back to a pool: <c>release</c>.</summary>
    public const string Release = "release";
}
