using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Testing.Telemetry.Exceptions;

/// <summary>Thrown by <see cref="ThrowingMetricRecorder"/> to simulate a failing metric sink.</summary>
/// <param name="metricName">The name of the metric that was being recorded.</param>
public class MetricRecordingException(string metricName)
    : ExternalDependencyException($"The metric sink failed to record '{metricName}'")
{
    /// <summary>The name of the metric that was being recorded.</summary>
    public string MetricName { get; } = metricName;
}
