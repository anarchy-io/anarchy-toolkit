# Anarchy.Toolkit.Infrastructure.Caching.DynamoDb

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Infrastructure · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

DynamoDB as the shared layer of the snapshot caches from `Anarchy.Toolkit.Infrastructure.Caching`.

```bash
dotnet add package Anarchy.Toolkit.Infrastructure.Caching.DynamoDb
```

- `ModuleDynamoDbCache` registers AWS's distributed cache provider (`AWS.AspNetCore.DistributedCacheProvider`) as the `IDistributedCache`.

## When to use it

Use it when a writer and its readers share snapshots through a DynamoDB table, for example an ECS job writing and
Lambda functions reading.

## How to use it

```csharp
builder.UseModule(new ModuleDynamoDbCache(cfg => new DynamoDBDistributedCacheOptions
{
    TableName = cfg["Cache:Table"],
    PartitionKeyName = "id",
    TTLAttributeName = "ttl"
}));
services.AddSnapshotCache<CarrierList>();
```

The module takes its options from the caller and reads no configuration section of its own. The provider uses the
registered `IAmazonDynamoDB` client, or adds one from the default AWS options; register your own client first to use
another endpoint such as DynamoDB Local.

See the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/) and [architecture guide](https://anarchy-io.github.io/anarchy-toolkit/guides/architecture.html).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
