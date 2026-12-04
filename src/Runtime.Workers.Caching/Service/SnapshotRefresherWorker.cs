using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Runtime.Workers.Caching.Entity;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Workers.Caching.Service;

/// <summary>
/// The single worker that refreshes every snapshot registered with <c>AddSnapshotLoader</c>: on each poll it loads
/// the due snapshots in parallel, each with its own timeout, and stores them in their snapshot caches.
/// </summary>
/// <remarks>
/// <para>With <see cref="SnapshotRefresherOptions.PreloadOnStart"/> every snapshot is loaded once while the host starts,
/// before the worker reports started. A failed or timed-out load keeps the last good snapshot; the snapshot's freshness
/// check (registered by <c>AddSnapshotLoader</c>) reports it once it gets too old.</para>
/// <para>Each load records <c>snapshot_refresher.load.execution_time</c> and <c>snapshot_refresher.load.execution_count</c>,
/// tagged <c>snapshot</c> (the type name), <c>outcome</c> (<c>success</c>, <c>failure</c> or <c>timeout</c>) and
/// <c>success</c>.</para>
/// </remarks>
internal sealed class SnapshotRefresherWorker : ResilientWorkerBase
{
    private readonly IReadOnlyList<ISnapshotRefreshJob> _jobs;
    private readonly SnapshotRefresherOptions _options;

    public SnapshotRefresherWorker(AppTelemetry telemetry,
                                   IEnumerable<ISnapshotRefreshJob> jobs,
                                   SnapshotRefresherOptions options,
                                   IServiceProvider serviceProvider,
                                   IHostApplicationLifetime? hostLifetime = null)
        : base(telemetry, options.Worker, serviceProvider, hostLifetime,
            options.PollInterval.TotalSeconds, options.PollInterval.TotalSeconds)
    {
        _jobs = jobs.ToArray();
        _options = options;
    }

    /// <summary>Loads every snapshot once (when enabled), then starts the loop.</summary>
    /// <param name="cancellationToken">Cancelled when the start is aborted.</param>
    /// <returns>A task that completes once the preload ended and the loop started.</returns>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_options.PreloadOnStart)
        {
            await RunDueJobsAsync(cancellationToken);
        }

        await base.StartAsync(cancellationToken);
    }

    protected override Task<bool> PerformWorkAsync(CancellationToken token) => RunDueJobsAsync(token);

    private async Task<bool> RunDueJobsAsync(CancellationToken token)
    {
        var ran = await Task.WhenAll(_jobs.Select(job => job.RunIfDueAsync(token)));
        return ran.Any(r => r);
    }
}
