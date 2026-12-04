## Releases

### 3.0.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 3.0.0

- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/` and helpers live in `Helpers/<Subject>/`, with namespaces following their folders (for example `Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection`): update `using` directives.
- **Breaking:** exceptions and converters found among extensions and helpers move to their own folders and namespaces.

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

- feat: `LocalPorts` (moved from Build.Cli), now generic, with a configurable first port, `IsAvailable` and `FindAvailable`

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

- Introduced entity contracts, shared exceptions and dependency-injection module composition.
