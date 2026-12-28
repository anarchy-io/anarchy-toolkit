## Releases

### 4.5.0

- Uses the updated database session entry and cleanup behavior together with the Testing package fixture updates.

### 4.4.0

- chore(deps): Upgrade the AWS SDK, IdentityModel and MySqlConnector dependencies
  > Moves AWSSDK.Core, KeyManagementService, SQS, SecretsManager and SimpleNotificationService to their latest 4.1.10x builds, the IdentityModel token packages to 8.26.0 and MySqlConnector to 3.1.0.
- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- feat(Testing): Add a throwing metric recorder and series lookup, and skip uninvocable fixture constructors
  > `ThrowingMetricRecorder` proves that a failing metric sink does not break business flow, and `InMemoryMetricRecorder.Series` finds the records carrying a set of tags.
  >
  > `EntityFixtureBase` skips constructors with ref struct or pointer parameters, which reflection cannot invoke, and names the constructor that failed.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- feat(Testing.Db): Simulate failures to open in the recording connection
- feat(Infrastructure.Persistence.Db): Measure pools, retries and queries, and stop leaking connections
  > Policies record the callback's time apart from the connection's acquisition, retries are counted by attempt, and pools count where connections come from and go to, tagged with the writer or reader pool. Policies release the connection before recording metrics. A connection that fails to open or be prepared is now disposed and the original exception propagates; before, it was dropped undisposed.
  >
  > Pools take part in process snapshots: idle connections and the driver's own pool are cleared before a snapshot and after a restore.
- feat(Infrastructure.Persistence.Db.Mysql): Tag metrics by pool and clear MySqlConnector pools around snapshots
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- fix(Infrastructure.Persistence.Db): Empty the pool even when disposing a connection fails
  > The first disposal failure left the remaining idle connections in the pool, so a connection opened before a process snapshot could be handed out after the restore. Every idle connection is now removed and the driver's pool cleared, then the failures are thrown together as a `DbConnectionPoolDisposalException`, an `AggregateException`.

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

- New package identity, renamed from `Anarchy.Toolkit.Testing.Mysql`; versions below are historical releases under that package ID.
- Include the unit-of-work failure handling and provider-neutral telemetry changes in the shared database test kit.

### Historical releases under `Anarchy.Toolkit.Testing.Mysql`

### 1.2.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.2.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1

### 1.1.6

- docs: expand XML docblocks across all projects for the DocFX API reference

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

- Updated the database testing and MySQL persistence dependencies alongside configurable maximum pool size support.

### 1.0.1

- Added a package-specific NuGet README.

### 1.0.0

- Introduced MySQL integration test helpers, including a singleton variant and options mapper.
