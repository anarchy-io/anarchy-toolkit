namespace Anarchy.Toolkit.Runtime.Workers.Caching.Entity;

/// <summary>How often and for how long the snapshot refresher loads one snapshot.</summary>
public sealed class SnapshotLoaderOptions
{
    /// <summary>The time between two loads. Defaults to five minutes.</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long one load may take before it is abandoned and counted as failed. Defaults to one minute.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(1);
}
