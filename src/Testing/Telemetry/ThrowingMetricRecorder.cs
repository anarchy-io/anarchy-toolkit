using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Testing.Telemetry.Exceptions;

namespace Anarchy.Toolkit.Testing.Telemetry;

/// <summary>
/// An <see cref="IMetricRecorder"/> that throws a <see cref="MetricRecordingException"/>, so tests can prove that a
/// failing metric sink does not break the code under test.
/// </summary>
/// <remarks>Thread-safe. The operations that do not throw discard the metric.</remarks>
/// <param name="failingKinds">The operations that throw; every operation throws when none is given.</param>
/// <example>
/// <code language="csharp">
/// using var capture = new TestTelemetry();
/// var telemetry = new AppTelemetry(new CoreTelemetry(capture.Core.Logger, new ThrowingMetricRecorder()));
/// </code>
/// </example>
public sealed class ThrowingMetricRecorder(params MetricKind[] failingKinds) : IMetricRecorder
{
    private int _attempts;

    /// <summary>The number of metrics received so far, whether or not recording them threw.</summary>
    public int Attempts => Volatile.Read(ref _attempts);

    /// <inheritdoc />
    public void IncrementCounter(string name, long amount = 1, params KeyValuePair<string, object?>[] tags) =>
        Record(MetricKind.Counter, name);

    /// <inheritdoc />
    public void RecordGauge(string name, double value, params KeyValuePair<string, object?>[] tags) =>
        Record(MetricKind.Gauge, name);

    /// <inheritdoc />
    public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags) =>
        Record(MetricKind.Histogram, name);

    /// <inheritdoc />
    public void RecordDuration(string name, TimeSpan duration, params KeyValuePair<string, object?>[] tags) =>
        Record(MetricKind.Duration, name);

    private void Record(MetricKind kind, string name)
    {
        Interlocked.Increment(ref _attempts);
        if (failingKinds.Length == 0 || failingKinds.Contains(kind))
        {
            throw new MetricRecordingException(name);
        }
    }
}
