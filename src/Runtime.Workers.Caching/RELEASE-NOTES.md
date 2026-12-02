## Releases

### 1.1.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 1.0.0

- Add `ISnapshotLoader<T>`, `SnapshotLoaderOptions`, `SnapshotRefresherOptions`, `AddSnapshotLoader<T, TLoader>` and `AddSnapshotRefresher`: one worker loads every registered snapshot on its interval, in parallel and each with its own timeout, preloads on start and keeps the last good snapshot on failure.
