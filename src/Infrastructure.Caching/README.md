# Anarchy.Toolkit.Infrastructure.Caching

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Infrastructure · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

A typed snapshot cache shared by one writer (a refresher job) and many readers (APIs), built on .NET's `HybridCache`.

```bash
dotnet add package Anarchy.Toolkit.Infrastructure.Caching
```

- `CacheSnapshot<T>` holds a value and the time it was refreshed.
- `ISnapshotCache<T>` reads and writes it. `GetAsync` is read-only: a miss returns `null`, stores nothing and runs no factory, so readers fail closed and only the writer fills the cache.
- `SnapshotCacheOptions<T>` sets, per cached type, the key, the shared layer's expiration, the local memory layer's time-to-live and the maximum age.
- `SnapshotFreshnessHealthCheck<T>` fails while the snapshot is missing or older than its maximum age.

## When to use it

Use it when a background job loads data and stores it for other processes to read. The shared layer is any
`IDistributedCache`: add `Anarchy.Toolkit.Infrastructure.Caching.Redis` or `Anarchy.Toolkit.Infrastructure.Caching.DynamoDb`.
Without one, the cache is local to the process.

## How to use it

```csharp
services.AddSnapshotCache(new SnapshotCacheOptions<CarrierList>
{
    LocalCacheExpiration = TimeSpan.FromSeconds(30),
    MaxAge = TimeSpan.FromMinutes(15)
});

// Writer
await cache.SetAsync(carriers, cancellationToken);

// Reader
var snapshot = await cache.GetAsync(cancellationToken) ?? throw new CarriersUnavailableException();
```

`AddSnapshotCache<T>` registers `SnapshotFreshnessHealthCheck<T>` as its concrete type only, so it is not in the
health reports. `AddSnapshotFreshnessHealthCheck<T>()` adds it as a scoped `IHealthCheck` (once per type): it fails
until the first snapshot is stored and again once the snapshot is older than `MaxAge`. To refresh snapshots on an
interval, `AddSnapshotLoader<T, TLoader>()` from `Anarchy.Toolkit.Runtime.Workers.Caching` registers a loader, the
refresher worker and this check.

Registration uses `TryAdd`, so an application can replace any part. Values are serialized with System.Text.Json
unless you configure another `HybridCache` serializer. Hits, misses and writes are counted through `AppTelemetry`
when it is registered.

See the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/) and [architecture guide](https://anarchy-io.github.io/anarchy-toolkit/guides/architecture.html).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
