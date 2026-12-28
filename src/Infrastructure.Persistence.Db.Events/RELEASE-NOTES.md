## Releases

### 3.3.0

- Event ID lookups report `EntityNotFoundException` for zero rows as documented. Multiple rows still surface an error.
- Uses the updated database session entry and cleanup behavior.

### 3.2.0

- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- feat(Infrastructure.Persistence.Db): Measure pools, retries and queries, and stop leaking connections
  > Policies record the callback's time apart from the connection's acquisition, retries are counted by attempt, and pools count where connections come from and go to, tagged with the writer or reader pool. Policies release the connection before recording metrics. A connection that fails to open or be prepared is now disposed and the original exception propagates; before, it was dropped undisposed.
  >
  > Pools take part in process snapshots: idle connections and the driver's own pool are cleared before a snapshot and after a restore.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- fix(Infrastructure.Persistence.Db): Empty the pool even when disposing a connection fails
  > The first disposal failure left the remaining idle connections in the pool, so a connection opened before a process snapshot could be handed out after the restore. Every idle connection is now removed and the driver's pool cleared, then the failures are thrown together as a `DbConnectionPoolDisposalException`, an `AggregateException`.

### 3.1.3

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

### 3.1.2

- build(deps): Upgrade Dapper and xUnit
  > Upgrades Dapper to 2.1.100, removing the 2.1.79 pin, and xUnit v3 to 4.0.4 with its Visual Studio runner at 4.0.2.
- chore(release): Bump packages depending on Dapper and xUnit

### 3.1.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 3.1.0

- Update dependencies for the current package release.

### 3.0.0

- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- build(solution): Register cache packages and update tooling

### 2.0.0

- **Breaking:** types follow the new `Core` and `Infrastructure.Persistence.Db` namespaces.
- **Breaking:** depends on the new major versions of `Core.Events` and `Infrastructure.Persistence.Db`.

### 1.0.0

- Introduce relational event-store repository bases, Outbox contracts and records, a type identifier resolver, and a rollback handler.
- Support round-tripping event custom attributes through consumer-owned SQL as a JSON object.
