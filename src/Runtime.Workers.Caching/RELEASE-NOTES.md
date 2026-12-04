## Releases

### 1.1.2

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 1.1.1

- feat(Automation)!: Scaffold test suites, single-app prefix layouts and multi-trigger Lambda APIs
  > - `anarchy-toolkit scaffold tests <kind> --for <project>` adds a source project reference and its mirrored test folder; generated web applications get dependency-injection tests.
  > - Prefix single-app bootstraps generate one `Apps.<name>` project without a separate Runtime library; `tests/Common` references it, or the outermost library.
  > - API Lambda handlers serve REST API, HTTP API v2 and Application Load Balancer triggers; entry points add the Systems Manager Parameter Store once when they reference `Bootstrap.Aws`.
  > - Worker correlation options, shared auth settings for web applications only, and release notes that render commit bodies as blockquotes.
  >
  > BREAKING CHANGE: generated Lambda handler names and the container Parameter Store configuration differ from earlier scaffolds.

### 1.1.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 1.0.0

- Add `ISnapshotLoader<T>`, `SnapshotLoaderOptions`, `SnapshotRefresherOptions`, `AddSnapshotLoader<T, TLoader>` and `AddSnapshotRefresher`: one worker loads every registered snapshot on its interval, in parallel and each with its own timeout, preloads on start and keeps the last good snapshot on failure.
