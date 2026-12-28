## Releases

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
