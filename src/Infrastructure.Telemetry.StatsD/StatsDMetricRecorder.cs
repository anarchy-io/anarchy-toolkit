using Anarchy.Toolkit.Core.Telemetry;
using StatsdClient;
using System.Globalization;

namespace Anarchy.Toolkit.Infrastructure.Telemetry.StatsD;

/// <summary>Records toolkit metrics using an application-owned DogStatsD client.</summary>
/// <remarks>Durations are samples, not DogStatsD timers. The client is not disposed here.</remarks>
public sealed class StatsDMetricRecorder : IMetricRecorder, IFlushableMetricRecorder
{
    private readonly IDogStatsd _client;
    private readonly bool _useDistributions;
    private readonly StatsDDurationUnit _durationUnit;

    /// <summary>Records durations in seconds, using histograms or distributions.</summary>
    public StatsDMetricRecorder(IDogStatsd client, bool useDistributions = false)
        : this(client, new StatsDTelemetryOptions { UseDistributions = useDistributions })
    {
    }

    /// <summary>Records metrics using the supplied options, copied at construction.</summary>
    public StatsDMetricRecorder(IDogStatsd client, StatsDTelemetryOptions options)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        ArgumentNullException.ThrowIfNull(options);
        if (options.DurationUnit is not StatsDDurationUnit.Seconds and not StatsDDurationUnit.Milliseconds)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.DurationUnit, "Unsupported duration unit.");
        }

        _useDistributions = options.UseDistributions;
        _durationUnit = options.DurationUnit;
    }

    /// <inheritdoc />
    public void IncrementCounter(string name, long amount = 1, params KeyValuePair<string, object?>[] tags)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _client.Counter(name, amount, tags: FormatTags(tags));
    }

    /// <inheritdoc />
    public void RecordGauge(string name, double value, params KeyValuePair<string, object?>[] tags)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _client.Gauge(name, value, tags: FormatTags(tags));
    }

    /// <inheritdoc />
    public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_useDistributions)
        {
            _client.Distribution(name, value, tags: FormatTags(tags));
        }
        else
        {
            _client.Histogram(name, value, tags: FormatTags(tags));
        }
    }

    /// <inheritdoc />
    public void RecordDuration(string name, TimeSpan duration, params KeyValuePair<string, object?>[] tags) =>
        RecordHistogram(name, _durationUnit == StatsDDurationUnit.Seconds ? duration.TotalSeconds : duration.TotalMilliseconds,
            tags);

    /// <summary>Flushes the client synchronously after checking cancellation.</summary>
    /// <remarks>The client has no cancellable flush API; cancellation cannot interrupt a flush in progress.</remarks>
    public Task FlushAsync(CancellationToken? cancellationToken = null)
    {
        if (cancellationToken is { IsCancellationRequested: true } token)
        {
            return Task.FromCanceled(token);
        }

        try
        {
            _client.Flush();
            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }

    private static string[] FormatTags(KeyValuePair<string, object?>[] tags) =>
        tags.Where(tag => tag.Value is not null)
            .Select(tag => $"{tag.Key}:{FormatValue(tag.Value!)}")
            .ToArray();

    private static string FormatValue(object value) => value switch
    {
        bool boolean => boolean ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
