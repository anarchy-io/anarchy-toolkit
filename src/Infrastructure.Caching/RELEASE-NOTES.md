## Releases

### 1.1.0

- Add `AddSnapshotFreshnessHealthCheck<T>()`, which adds the snapshot's freshness check to the health reports (opt-in; `AddSnapshotCache<T>` still registers only the concrete check).

### 1.0.0

- Add `CacheSnapshot<T>`, `ISnapshotCache<T>` over `HybridCache` with a read-only `GetAsync` and per-type options, `SnapshotFreshnessHealthCheck<T>` and `AddSnapshotCache<T>`.
