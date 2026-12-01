# Anarchy.Toolkit.Runtime.Workers.Caching

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

The snapshot refresher: a worker that keeps the typed snapshots of `Anarchy.Toolkit.Infrastructure.Caching` up to date.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Workers.Caching
```

## When to use it

Use it in the job or worker that writes the snapshots readers take from `ISnapshotCache<T>` (for example a carrier
list read by several APIs from Redis). Each snapshot gets a loader that reads its source of truth; one worker calls the
loaders on an interval and stores their values. Readers only need `Infrastructure.Caching` and the shared store's
package.

## How to use it

```csharp
public sealed class CarrierListLoader(ICarrierRepository carriers) : ISnapshotLoader<CarrierList>
{
    public async Task<CarrierList> LoadAsync(CancellationToken? cancellationToken = null) =>
        new(await carriers.ListAsync(cancellationToken));
}

services
    .UseModule(new ModuleRedisCache(c => c.GetRequired<RedisCacheOptions>("Redis")), configuration, environment)
    .AddSnapshotCache(new SnapshotCacheOptions<CarrierList> { MaxAge = TimeSpan.FromMinutes(30) })
    .AddSnapshotLoader<CarrierList, CarrierListLoader>(c => new SnapshotLoaderOptions {
        Interval = TimeSpan.FromMinutes(10),
        Timeout = TimeSpan.FromSeconds(30)
    });
```

`AddSnapshotLoader<T, TLoader>(configure)` registers, with `TryAdd`:

- `TLoader` as the scoped `ISnapshotLoader<T>`, resolved from a new scope for every load;
- the snapshot cache of `T` and its freshness check as an `IHealthCheck` (`AddSnapshotFreshnessHealthCheck<T>`);
- the refresher worker, once for every loader. Call `AddSnapshotRefresher(configure)` first to set its options.

| `SnapshotLoaderOptions` | Default | Effect |
|---|---|---|
| `Interval` | 5 minutes | Time between two loads of this snapshot |
| `Timeout` | 1 minute | A load still running after it is abandoned (even when the loader ignores its token) and counted as failed |

| `SnapshotRefresherOptions` | Default | Effect |
|---|---|---|
| `PollInterval` | 1 second | How often the worker checks which snapshots are due |
| `PreloadOnStart` | `true` | Loads every snapshot while the host starts, before the worker reports started |
| `Worker` | `ResilientWorkerOptions` defaults | Retry and failure policy of the worker loop itself |

## Behaviour

- **Parallel.** The due snapshots load at the same time, each with its own timeout, so a slow source does not delay
  the others.
- **Last good snapshot.** A failed or timed-out load stores nothing: readers keep the previous snapshot, and the loop
  goes on. The freshness check reports a snapshot once it is older than its `MaxAge`.
- **Readiness.** The freshness check fails until the first load succeeds. With `PreloadOnStart` that load happens
  before the host finishes starting; a failed preload does not stop the host.
- **Telemetry.** Each load records `snapshot_refresher.load.execution_time` and
  `snapshot_refresher.load.execution_count` through `AppTelemetry`, tagged `snapshot` (the type name), `outcome`
  (`success`, `failure` or `timeout`) and `success`; failures and timeouts are logged with the exception.

See the [Infrastructure.Caching README](https://github.com/anarchy-io/anarchy-toolkit/blob/main/src/Infrastructure.Caching/README.md) and the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
