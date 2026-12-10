## Releases

### 1.1.3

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

### 1.1.2

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 1.1.1

- feat(Automation)!: Scaffold test suites, single-app prefix layouts and multi-trigger Lambda APIs
  > - `anarchy-toolkit scaffold tests <kind> --for <project>` adds a source project reference and its mirrored test folder; generated web applications get dependency-injection tests.
  > - Prefix single-app bootstraps generate one `Apps.<name>` project without a separate Runtime library; `tests/Common` references it, or the outermost library.
  > - API Lambda handlers serve REST API, HTTP API v2 and Application Load Balancer triggers; entry points add the Systems Manager Parameter Store once when they reference `Bootstrap.Aws`.
  > - Worker correlation options, shared auth settings for web applications only, and release notes that render commit bodies as blockquotes.
  >
  > BREAKING CHANGE: generated Lambda handler names and the container Parameter Store configuration differ from earlier scaffolds.

### 1.1.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 1.0.0

- Add `ISnapshotLoader<T>`, `SnapshotLoaderOptions`, `SnapshotRefresherOptions`, `AddSnapshotLoader<T, TLoader>` and `AddSnapshotRefresher`: one worker loads every registered snapshot on its interval, in parallel and each with its own timeout, preloads on start and keeps the last good snapshot on failure.
