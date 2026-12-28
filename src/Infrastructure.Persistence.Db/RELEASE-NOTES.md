## Releases

### 5.3.0

- Observe cancellation before entering a managed session, release a connection if the flow context fails before entry, and keep the original failure when cleanup also fails.
- `DbPolicyBase` attaches the wrapped release failure to the original operation exception when both fail. Borrowed connections and release-only failure behavior are unchanged.

### 5.2.0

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

### 5.1.3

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

### 5.1.2

- build(deps): Upgrade Dapper and xUnit
  > Upgrades Dapper to 2.1.100, removing the 2.1.79 pin, and xUnit v3 to 4.0.4 with its Visual Studio runner at 4.0.2.
- chore(release): Bump packages depending on Dapper and xUnit

### 5.1.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 5.1.0

- Update dependencies for the current package release.

### 5.0.0

- Add connection and retry options, keyed reader/writer services and database duration metrics.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- build(solution): Register cache packages and update tooling

### 4.0.0

- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- **Breaking:** depends on the new major versions of `Core` and `Core.Persistence.Abstractions`.

### 3.0.0

- Breaking: Keep the relational package generic; event-store bases and Outbox contracts are in `Infrastructure.Persistence.Db.Events`, and reusable attribute-ID resolution is in `Core.Persistence.Abstractions`.

### 2.0.1

- chore(build): Format package release notes property

### 2.0.0

- Preserve the original session failure when transaction startup, rollback or cleanup fails; propagate caller cancellation and reject concurrent sessions.
- Reject repeated transaction starts and preserve both failures when transaction and connection cleanup fail.
- Make transaction ownership explicit with `RunInJoinedSessionAsync` and `RunInJoinedOrManagedSessionAsync`; participants cannot begin, commit or roll back the caller's transaction.
- Roll back only pending transactions, explicitly roll back what a `RunInSessionAsync` callback left open, and stop reporting post-commit notification failures as commit failures.
- Check cancellation before an automatic commit and never interrupt a started commit; publish transaction lifecycle events with an uncancelled token.
- Discard the connection after a failed begin or commit, make session cleanup idempotent, and reject `BeginAsync`, `CommitAsync` and `RollbackAsync` calls from other async flows.

### 1.2.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.2.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1

### 1.1.5

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.1.4

- refactor(src): clean up code style across library packages

### 1.1.2

- build: migrate local automation to build tooling

### 1.1.1

- docs: expand package guides and release histories
- chore(deps): update AWS, Polly, and xUnit packages

### 1.1.0

- Added configurable maximum database connection pool size.

### 1.0.1

- Added a package-specific NuGet README.

### 1.0.0

- Introduced provider-agnostic relational repositories, units of work, connection configuration, event store support and health reporting.
