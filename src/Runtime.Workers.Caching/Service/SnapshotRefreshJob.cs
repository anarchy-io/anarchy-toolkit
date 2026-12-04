using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Caching.Service;
using Anarchy.Toolkit.Runtime.Workers.Caching.Entity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Anarchy.Toolkit.Runtime.Workers.Caching.Service;

/// <summary>One registered snapshot, loaded by the refresher when it is due.</summary>
internal interface ISnapshotRefreshJob
{
    /// <summary>The snapshot's name, used as the <c>snapshot</c> tag.</summary>
    string Name { get; }

    /// <summary>Loads and stores the snapshot when its interval has elapsed.</summary>
    /// <param name="cancellationToken">Cancelled when the host stops.</param>
    /// <returns>Whether a load was attempted.</returns>
    Task<bool> RunIfDueAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Loads the snapshot of <typeparamref name="T"/> through its <see cref="ISnapshotLoader{T}"/> and stores it in its
/// <see cref="ISnapshotCache{T}"/>. A failed or timed-out load stores nothing, so the last good snapshot is kept.
/// </summary>
/// <typeparam name="T">The snapshot's type.</typeparam>
internal sealed class SnapshotRefreshJob<T>(
    IServiceScopeFactory scopeFactory,
    ISnapshotCache<T> cache,
    SnapshotLoaderRegistration<T> registration,
    TimeProvider timeProvider,
    AppTelemetry telemetry) : ISnapshotRefreshJob
{
    internal static readonly CallSite LoadCallSite = new("SnapshotRefresher", "Load");

    private DateTimeOffset _nextDueAt = DateTimeOffset.MinValue;

    public string Name { get; } = typeof(T).Name;

    public async Task<bool> RunIfDueAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (now < _nextDueAt)
        {
            return false;
        }

        _nextDueAt = now + registration.Options.Interval;
        await LoadAsync(cancellationToken);
        return true;
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var timeout = registration.Options.Timeout;
        var startedAt = timeProvider.GetTimestamp();
        var outcome = "success";

        using var timeoutSource = new CancellationTokenSource(timeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var loader = scope.ServiceProvider.GetRequiredService<ISnapshotLoader<T>>();

            // WaitAsync enforces the timeout even when the loader ignores its token.
            var value = await loader.LoadAsync(linked.Token).WaitAsync(timeout, timeProvider, linked.Token);
            await cache.SetAsync(value, linked.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested &&
                                          exception is TimeoutException or OperationCanceledException)
        {
            outcome = "timeout";
            telemetry.LogWarning(LoadCallSite, exception,
                "Loading the {Snapshot} snapshot timed out after {Timeout}; the last good snapshot is kept", Name, timeout);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "failure";
            telemetry.LogError(LoadCallSite, exception,
                "Loading the {Snapshot} snapshot failed; the last good snapshot is kept", Name);
        }
        finally
        {
            KeyValuePair<string, object?>[] tags = [new("snapshot", Name), new("outcome", outcome), new("success", outcome == "success")];
            telemetry.RecordDuration(LoadCallSite, timeProvider.GetElapsedTime(startedAt), tags);
            telemetry.IncrementCounter(LoadCallSite, MetricSuffixes.ExecutionCount, 1, tags);
        }

        if (outcome == "success")
        {
            telemetry.Log(LogLevel.Debug, LoadCallSite, null, "Stored a new {Snapshot} snapshot", Name);
        }
    }
}

/// <summary>The loader options of <typeparamref name="T"/>, kept apart per type.</summary>
/// <typeparam name="T">The snapshot's type.</typeparam>
/// <param name="Options">The options.</param>
internal sealed record SnapshotLoaderRegistration<T>(SnapshotLoaderOptions Options);
