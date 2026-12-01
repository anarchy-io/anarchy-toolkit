namespace Anarchy.Toolkit.Infrastructure.Telemetry.StatsD;

/// <summary>Controls how toolkit metrics are mapped to DogStatsD.</summary>
public sealed class StatsDTelemetryOptions
{
    /// <summary>Use distributions instead of histograms for samples and durations. Defaults to false.</summary>
    public bool UseDistributions { get; set; }

    /// <summary>The unit for duration samples. Defaults to seconds.</summary>
    public StatsDDurationUnit DurationUnit { get; set; } = StatsDDurationUnit.Seconds;
}
