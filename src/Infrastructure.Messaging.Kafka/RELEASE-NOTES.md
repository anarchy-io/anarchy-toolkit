## Releases

### 2.2.2

- chore(build): Keep NuGet advisories as warnings in this repository
  > NU1901-NU1904 are listed in WarningsNotAsErrors so a newly reported advisory cannot turn TreatWarningsAsErrors into a build failure on an otherwise unchanged commit.
- chore(deps): Upgrade outdated NuGet dependencies
  > Moves the AWS SDK, Microsoft.Extensions/ASP.NET Core (10.0.16), NuGet client libraries,
  > System.Security.Cryptography and the test SDK to their latest versions; the
  > Mvc.NewtonsoftJson advisory is cleared.
- chore(release): Bump packages affected by the dependency upgrade
  > Patch bumps for every package whose dependencies were upgraded, with their dependents.
  > Automation, Automation.Build, Automation.Build.Cli and Testing.Automation keep the minor
  > versions already planned on this branch.

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Document the correlation enricher from `Infrastructure.CorrelationId`.
- Update dependencies for the current package release.

### 2.1.0

- Support outbound message enrichers and keyed publisher overrides.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams

### 2.0.0

- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- **Breaking:** the Kafka header exceptions move to `Helpers/MessageBroker/Exceptions/`.
- **Breaking:** depends on the new major versions of `Core` and `Core.Messaging.Abstractions`.

### 1.0.0

- Introduced a Kafka message publisher, inbound mapping and dependency-injection module.
