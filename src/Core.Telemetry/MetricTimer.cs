using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Core.Telemetry;

/// <summary>Records a duration once, when disposed.</summary>
/// <remarks>
/// Created by <see cref="AppTelemetry.StartTimer(string, KeyValuePair{string, object?}[])"/>, which also logs a warning
/// when the recorder fails. Disposing never throws, so a failing recorder cannot hide the exception of a
/// <see langword="using"/> block.
/// </remarks>
public sealed class MetricTimer : IDisposable
{
    private readonly long _started = Stopwatch.GetTimestamp();
    private readonly AppTelemetry _telemetry;
    private readonly string _name;
    private readonly KeyValuePair<string, object?>[] _tags;
    private int _disposed;

    /// <summary>Starts a timer on a recorder, without a logger: a failure of the recorder is discarded.</summary>
    /// <param name="metrics">The recorder the duration goes to.</param>
    /// <param name="name">The metric name.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public MetricTimer(IMetricRecorder metrics, string name, KeyValuePair<string, object?>[] tags)
        : this(new AppTelemetry(new CoreTelemetry(NullLogger.Instance, metrics)), name, tags)
    {
    }

    internal MetricTimer(AppTelemetry telemetry, string name, KeyValuePair<string, object?>[] tags)
    {
        _telemetry = telemetry;
        _name = name;
        _tags = tags;
    }

    /// <summary>The time elapsed since the timer started.</summary>
    public TimeSpan Elapsed => Stopwatch.GetElapsedTime(_started);

    /// <summary>Stops the timer and records its duration; subsequent calls do nothing.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _telemetry.RecordDuration(_name, Elapsed, _tags);
        }
    }
}
