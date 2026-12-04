## Releases

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 2.1.0

- `DiFactory.AddDefaults` registers `MetricsFlushOnShutdownService` once: buffered metrics are flushed when the host stops.
- Add `AppHostBuilder.CreateJobBuilder`, `CreateWorkerBuilder` and `CreateBaseBuilder`, which return the host builder before `Build()`, and make `UseStartup(Type, appRunnerType)` public.

### 2.0.0

- Add host-builder hooks and injectable host context; preserve caller-registered defaults.
- Update dependencies for the current package release.

### 1.0.0

- Renamed from `Anarchy.Toolkit.Hosting`, whose last release was 2.0.1; the releases below were published under that name.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- Lambda hosting moves to the opt-in `Anarchy.Toolkit.Runtime.Aws`.

### 2.0.1

- chore(build): Format package release notes property

### 2.0.0

- feat(automation): establish onboarding and layering conventions
- feat(telemetry)!: introduce provider-neutral application telemetry
- refactor(packages)!: restructure persistence and automation packages
- refactor(infrastructure.correlationid)!: decouple correlation scopes from Serilog
- refactor(core)!: reshape telemetry, event and health contracts
- refactor(telemetry)!: remove legacy APIs and simplify namespaces

### 1.1.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.1.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1

### 1.0.7

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.0.6

- refactor(src): clean up code style across library packages
- chore(deps): update AWS SDK, Lambda ASP.NET Core server and MySqlConnector packages

### 1.0.5

- chore(deps): update AWS SDK packages

### 1.0.3

- build: migrate local automation to build tooling

### 1.0.2

- docs: expand package guides and release histories
- chore(deps): update AWS, Polly, and xUnit packages

### 1.0.1

- Added a package-specific NuGet README.

### 1.0.0

- Introduced the startup contract, host builder, dependency-injection factory and job and worker entry-point bases.
