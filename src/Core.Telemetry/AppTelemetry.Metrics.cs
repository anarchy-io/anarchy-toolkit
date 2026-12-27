using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;

namespace Anarchy.Toolkit.Core.Telemetry;

[SuppressMessage("Usage", "CA2254:Template should be a static expression",
    Justification = "Templates are supplied by the callers and prefixed with the call site.")]
public sealed partial class AppTelemetry
{
    private static readonly CallSite MetricFailureCallSite = new(nameof(AppTelemetry), "RecordMetric");

    #region IncrementCounter

    /// <summary>Adds to a counter.</summary>
    /// <param name="name">The metric name.</param>
    /// <param name="amount">The amount to add.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void IncrementCounter(string name, long amount = 1, params KeyValuePair<string, object?>[] tags) =>
        Record(IncrementCounterTo, name, amount, tags);

    /// <summary>Adds to the counter <c>{class_name}.{method_name}.{suffix}</c>.</summary>
    /// <param name="callSite">The call site naming the metric.</param>
    /// <param name="suffix">The suffix, usually one of <see cref="MetricSuffixes"/>.</param>
    /// <param name="amount">The amount to add.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void IncrementCounter(CallSite callSite, string suffix, long amount = 1, params KeyValuePair<string, object?>[] tags) =>
        Record(IncrementCounterTo, MetricName(callSite, suffix), amount, tags);

    #endregion

    #region RecordGauge

    /// <summary>Records the current value of a gauge.</summary>
    /// <param name="name">The metric name.</param>
    /// <param name="value">The current value.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void RecordGauge(string name, double value, params KeyValuePair<string, object?>[] tags) =>
        Record(RecordGaugeTo, name, value, tags);

    /// <summary>Records the current value of the gauge <c>{class_name}.{method_name}.{suffix}</c>.</summary>
    /// <param name="callSite">The call site naming the metric.</param>
    /// <param name="suffix">The metric suffix.</param>
    /// <param name="value">The current value.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void RecordGauge(CallSite callSite, string suffix, double value, params KeyValuePair<string, object?>[] tags) =>
        Record(RecordGaugeTo, MetricName(callSite, suffix), value, tags);

    #endregion

    #region RecordHistogram

    /// <summary>Records a histogram sample.</summary>
    /// <param name="name">The metric name.</param>
    /// <param name="value">The sampled value.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags) =>
        Record(RecordHistogramTo, name, value, tags);

    /// <summary>Records a sample in the histogram <c>{class_name}.{method_name}.{suffix}</c>.</summary>
    /// <param name="callSite">The call site naming the metric.</param>
    /// <param name="suffix">The metric suffix.</param>
    /// <param name="value">The sampled value.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void RecordHistogram(CallSite callSite, string suffix, double value, params KeyValuePair<string, object?>[] tags) =>
        Record(RecordHistogramTo, MetricName(callSite, suffix), value, tags);

    #endregion

    #region RecordDuration

    /// <summary>Records a duration, in seconds.</summary>
    /// <param name="name">The metric name.</param>
    /// <param name="duration">The measured duration.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void RecordDuration(string name, TimeSpan duration, params KeyValuePair<string, object?>[] tags) =>
        Record(RecordDurationTo, name, duration, tags);

    /// <summary>Records a duration, in seconds, as <c>{class_name}.{method_name}.execution_time</c>.</summary>
    /// <param name="callSite">The call site naming the metric.</param>
    /// <param name="duration">The measured duration.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    public void RecordDuration(CallSite callSite, TimeSpan duration, params KeyValuePair<string, object?>[] tags) =>
        Record(RecordDurationTo, MetricName(callSite, MetricSuffixes.ExecutionTime), duration, tags);

    #endregion

    #region StartTimer

    /// <summary>Starts a timer that records its duration when disposed.</summary>
    /// <param name="name">The metric name.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    /// <returns>The running timer.</returns>
    public MetricTimer StartTimer(string name, params KeyValuePair<string, object?>[] tags) =>
        new(this, name, [.. tags]);

    /// <summary>
    /// Starts a timer that records its duration as <c>{class_name}.{method_name}.execution_time</c> when disposed.
    /// </summary>
    /// <param name="callSite">The call site naming the metric.</param>
    /// <param name="tags">Low-cardinality tags.</param>
    /// <returns>The running timer.</returns>
    public MetricTimer StartTimer(CallSite callSite, params KeyValuePair<string, object?>[] tags) =>
        new(this, MetricName(callSite, MetricSuffixes.ExecutionTime), [.. tags]);

    #endregion

    #region Record

    private static void IncrementCounterTo(IMetricRecorder recorder, string name, long amount,
                                           KeyValuePair<string, object?>[] tags) =>
        recorder.IncrementCounter(name, amount, tags);

    private static void RecordGaugeTo(IMetricRecorder recorder, string name, double value,
                                      KeyValuePair<string, object?>[] tags) =>
        recorder.RecordGauge(name, value, tags);

    private static void RecordHistogramTo(IMetricRecorder recorder, string name, double value,
                                          KeyValuePair<string, object?>[] tags) =>
        recorder.RecordHistogram(name, value, tags);

    private static void RecordDurationTo(IMetricRecorder recorder, string name, TimeSpan duration,
                                         KeyValuePair<string, object?>[] tags) =>
        recorder.RecordDuration(name, duration, tags);

    // Metrics are often recorded in finally blocks: a failing recorder must not break the caller nor hide its exception.
    private void Record<TValue>(Action<IMetricRecorder, string, TValue, KeyValuePair<string, object?>[]> record,
                                string name, TValue value, KeyValuePair<string, object?>[] tags)
    {
        try
        {
            record(Metrics, name, value, tags);
        }
        catch (Exception exception)
        {
            TryLog(LogLevel.Warning, MetricFailureCallSite, exception, "Failed to record the metric {MetricName}", name);
        }
    }

    #endregion
}
