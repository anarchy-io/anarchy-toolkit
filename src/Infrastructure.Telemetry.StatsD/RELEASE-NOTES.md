## Releases

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Document that the toolkit's Lambda entry points and hosts flush the recorder; `FlushMetricsAsync` is the never-throwing way to flush elsewhere.
- Update dependencies for the current package release.

### 2.1.0

- Add recorder flush support and configurable duration units and distributions; defaults remain seconds and histograms.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams

### 2.0.0

- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- **Breaking:** depends on the new major versions of `Core.Telemetry`.

### 1.0.0

- Added an optional DogStatsD metric recorder, DI registration and telemetry module with configurable distribution metrics.
