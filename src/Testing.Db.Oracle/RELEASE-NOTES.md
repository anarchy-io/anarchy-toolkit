## Releases

### 4.3.1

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

### 4.3.0

- build: Treat warnings as errors by default in this repository
  > The root 'Directory.Build.props' now sets `TreatWarningsAsErrors` to `true`, so contributor commands no longer pass the flag.
- feat(Testing): Add reusable host and HTTP test fakes
  > Add configurable host-environment creation, a host-lifetime fake, and a delegate HTTP handler to the existing base kit without adding provider SDK dependencies. Move the generic TestCaseBase<TAppSettings> declaration into its own file and migrate matching worker, environment and HTTP handler setups.
- feat(Testing.Db): Add provider-neutral database test doubles
  > Promote the lifecycle-recording connection/transaction pair and generic test dialect into the existing Testing.Db kit. Add a callback-forwarding IStoragePolicy fake that requires an explicit envelope and makes no connection, retry or transaction claims, then migrate the matching database unit-test helpers.

### 4.2.2

- build(deps): Upgrade Dapper and xUnit
  > Upgrades Dapper to 2.1.100, removing the 2.1.79 pin, and xUnit v3 to 4.0.4 with its Visual Studio runner at 4.0.2.
- chore(release): Bump packages depending on Dapper and xUnit

### 4.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 4.2.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 4.1.0

- Update dependencies for the current package release.

### 4.0.0

- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Testing): Extend mock server and AWS test helpers
- build(solution): Register cache packages and update tooling

### 3.0.0

- **Breaking:** the helpers move to `Helpers/Database/` with a matching namespace.
- **Breaking:** depends on the new major versions of `Testing.Db`.

### 2.0.0

- Update dependencies for the relational event-persistence split and event contract changes.

### 1.0.1

- chore(build): Format package release notes property

### 1.0.0

- New package identity, renamed from `Anarchy.Toolkit.Testing.Oracle`; versions below are historical releases under that package ID.
- Include the unit-of-work failure handling and provider-neutral telemetry changes in the shared database test kit.

### Historical releases under `Anarchy.Toolkit.Testing.Oracle`

### 1.2.2

- build(deps): drop package references already resolved transitively

### 1.2.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.2.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1

### 1.1.7

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.1.6

- References `Anarchy.Toolkit.Infrastructure.Persistence.Oracle` 1.1.5, aligned with the .NET 10 LTS.

### 1.1.5

- refactor(src): clean up code style across library packages
- chore(deps): update AWS SDK, Lambda ASP.NET Core server and MySqlConnector packages

### 1.1.4

- chore(deps): update AWS SDK packages

### 1.1.2

- build: migrate local automation to build tooling

### 1.1.1

- docs: expand package guides and release histories
- chore(deps): update AWS, Polly, and xUnit packages

### 1.1.0

- Updated the database testing and Oracle persistence dependencies alongside configurable maximum pool size support.

### 1.0.1

- Added a package-specific NuGet README.

### 1.0.0

- Introduced Oracle integration test helpers, including a singleton variant and options mapper.
