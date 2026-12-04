## Releases

### 4.1.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 4.1.0

- `AddMicrosoftHealthCheck` registers a check name once: repeated calls with the same name no longer duplicate the check.

### 4.0.0

- **Breaking:** health checks use scoped `IEnumerable<IHealthCheck>`; `ApplicationInformation` and `OperatingSystemInfo` moved from Runtime.Workers into Core.Health namespaces. Update imports and constructor calls.
- Add configurable health endpoints and response writers, plus an adapter for Microsoft health checks.
- feat(Core)!: Add health and telemetry extension points
- build(solution): Register cache packages and update tooling

### 3.0.0

- **Breaking:** types moved to folders and namespaces that follow the conventions.
- **Breaking:** depends on the new major versions of `Core`.

### 2.0.1

- chore(build): Format package release notes property

### 2.0.0

- feat(automation): establish onboarding and layering conventions
- feat(telemetry)!: introduce provider-neutral application telemetry
- refactor(packages)!: restructure persistence and automation packages
- refactor(core)!: reshape telemetry, event and health contracts
- refactor(telemetry)!: remove legacy APIs and simplify namespaces

### 1.1.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.1.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1

### 1.0.6

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.0.5

- refactor(src): clean up code style across library packages

### 1.0.3

- build: migrate local automation to build tooling

### 1.0.2

- docs: expand package guides and release histories

### 1.0.1

- Added a package-specific NuGet README.

### 1.0.0

- Introduced health check entities and reports, build metadata and health reporting abstractions.
