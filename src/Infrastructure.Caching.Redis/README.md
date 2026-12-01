# Anarchy.Toolkit.Infrastructure.Caching.Redis

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Infrastructure · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Redis as the shared layer of the snapshot caches from `Anarchy.Toolkit.Infrastructure.Caching`.

```bash
dotnet add package Anarchy.Toolkit.Infrastructure.Caching.Redis
```

- `ModuleRedisCache` registers Microsoft's StackExchange Redis provider (`Microsoft.Extensions.Caching.StackExchangeRedis`) as the `IDistributedCache`.

## When to use it

Use it when a writer and its readers share snapshots through Redis (for example ElastiCache).

## How to use it

```csharp
builder.UseModule(new ModuleRedisCache(cfg => new RedisCacheOptions
{
    Configuration = cfg["Cache:Redis"],
    InstanceName = "carriers:"
}));
services.AddSnapshotCache<CarrierList>();
```

The module takes its options from the caller and reads no configuration section of its own.

See the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/) and [architecture guide](https://anarchy-io.github.io/anarchy-toolkit/guides/architecture.html).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
