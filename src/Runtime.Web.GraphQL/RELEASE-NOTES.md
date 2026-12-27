## Releases

### 1.1.0

- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- chore(release): Bump the packages affected by the telemetry, snapshot, web and tooling changes
  > Every package gets a minor version: the snapshot contract added to Core cascades to its dependents, and the Automation and Testing packages gain features of their own.

### 1.0.0

- Renamed from `Anarchy.Toolkit.Web.GraphQL`, whose last release was 2.0.1; the releases below were published under that name.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.

### 2.0.1

- chore(build): Format package release notes property

### 2.0.0

- feat(automation): establish onboarding and layering conventions
- feat(telemetry)!: introduce provider-neutral application telemetry
- refactor(packages)!: restructure persistence and automation packages
- refactor(core)!: reshape telemetry, event and health contracts
- refactor(telemetry)!: remove legacy APIs and simplify namespaces

### 1.1.2

- build(deps): drop package references already resolved transitively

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

- Introduced a GraphQL schema base, route definitions and extensions for exposing GraphQL endpoints.
