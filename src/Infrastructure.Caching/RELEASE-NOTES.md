## Releases

### 1.2.0

- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.

### 1.1.2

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

### 1.1.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 1.1.0

- Add `AddSnapshotFreshnessHealthCheck<T>()`, which adds the snapshot's freshness check to the health reports (opt-in; `AddSnapshotCache<T>` still registers only the concrete check).

### 1.0.0

- Add `CacheSnapshot<T>`, `ISnapshotCache<T>` over `HybridCache` with a read-only `GetAsync` and per-type options, `SnapshotFreshnessHealthCheck<T>` and `AddSnapshotCache<T>`.
