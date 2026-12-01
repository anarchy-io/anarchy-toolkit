using Anarchy.Toolkit.Runtime.Workers.Service.Worker;

namespace Anarchy.Toolkit.Runtime.Workers.Caching.Entity;

/// <summary>Options of the single snapshot refresher worker shared by every registered loader.</summary>
public sealed class SnapshotRefresherOptions
{
    /// <summary>
    /// How often the worker checks which snapshots are due. Defaults to one second; a snapshot is loaded at most once
    /// per its <see cref="SnapshotLoaderOptions.Interval"/>.
    /// </summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Whether the worker loads every snapshot once while the host starts, before it reports started. Defaults to
    /// <see langword="true"/>. A failed preload does not stop the host: the snapshot's freshness check stays unhealthy
    /// until a load succeeds.
    /// </summary>
    public bool PreloadOnStart { get; init; } = true;

    /// <summary>
    /// The retry and failure behaviour of the worker loop. A failing loader never fails the loop (its last good
    /// snapshot is kept), so these only apply to unexpected failures of the worker itself.
    /// </summary>
    public ResilientWorkerOptions Worker { get; init; } = new();
}
