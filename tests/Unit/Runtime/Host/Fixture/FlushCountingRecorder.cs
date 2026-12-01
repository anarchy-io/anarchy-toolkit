using Anarchy.Toolkit.Core.Telemetry;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;

/// <summary>A buffering recorder that only counts its flushes; <see cref="FailFlush"/> makes them throw.</summary>
public sealed class FlushCountingRecorder : IMetricRecorder, IFlushableMetricRecorder
{
    private int _flushes;

    public int Flushes => _flushes;

    public bool FailFlush { get; set; }

    public AppTelemetry Telemetry => field ??= new AppTelemetry(new CoreTelemetry(NullLogger.Instance, this));

    public Task FlushAsync(CancellationToken? cancellationToken = null)
    {
        Interlocked.Increment(ref _flushes);
        return FailFlush ? Task.FromException(new InvalidOperationException("agent down")) : Task.CompletedTask;
    }

    public void IncrementCounter(string name, long amount = 1, params KeyValuePair<string, object?>[] tags) { }

    public void RecordGauge(string name, double value, params KeyValuePair<string, object?>[] tags) { }

    public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags) { }

    public void RecordDuration(string name, TimeSpan duration, params KeyValuePair<string, object?>[] tags) { }
}
