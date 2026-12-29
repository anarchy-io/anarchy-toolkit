## Releases

### 5.2.0

- feat(Infrastructure.Http): Add an opt-in outgoing header handler
  > `AddOutgoingHeader` forwards an ambient value on the clients that register it, for hosts without an `HttpContext`. The value is read on every send; null, blank and control-character values are skipped, a header the request already has is kept, and an added header is removed after the send so a retry reads the value again.
- chore(release): Bump the dependents of Infrastructure.Http
  > Minor bumps for the packages that depend on `Infrastructure.Http`, directly or through `Runtime.Web`, which gains the outgoing header handler.

### 5.1.0

- Uses the updated mock host and web packages. The default UI is covered by the configured control policy; custom paths outside `/__mock` need separate authorization and recording rules.

### 5.0.0

- **Breaking:** depends on `Anarchy.Toolkit.Runtime.Web` 4.0.0, which replaces the request log's `Path` property with `Route`; see its release notes.
- chore(deps): Upgrade the AWS SDK, IdentityModel and MySqlConnector dependencies
  > Moves AWSSDK.Core, KeyManagementService, SQS, SecretsManager and SimpleNotificationService to their latest 4.1.10x builds, the IdentityModel token packages to 8.26.0 and MySqlConnector to 3.1.0.
- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- feat(Runtime): Run process snapshot participants in order
  > `RunBeforeSnapshotAsync` and `RunAfterRestoreAsync` are the building blocks for hosts that support snapshots; a failing participant is logged and does not stop the others.
- fix(Runtime.Web): Keep collection items out of validation logs
  > `ModelStateValidationException` prints every collection as its number of items, so list contents no longer reach the logs. It also no longer throws when the invalid model is itself a list or a string, which turned a bad request into a server error.
- feat(Runtime.Web): Measure failed and cold requests, and log route patterns
  > Requests that throw are now measured, tagged 500 unless the response had started; request methods are bounded; and the first request to each action is tagged `cold_start` and records `jit_time`.
  >
  > The finish log carries the matched route pattern instead of the requested path, which can hold identifiers or secrets: its property is now `Route` instead of `Path`, so update log queries that use it.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- fix(Runtime): Run the remaining snapshot participants when one cannot be created or ordered
  > A constructor, factory or `Order` getter that threw skipped every participant, including the clean-up of the database pools before a snapshot and after a restore. Only the failing participant is now logged and skipped.

### 4.1.1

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

### 4.1.0

- feat(Runtime.Web): Let modules add REST middleware before the endpoints
  > 'AddToolkitRestPipelineStep' registers a step that 'UseToolkitMiddlewaresRest' applies, through 'UseToolkitRestPipelineSteps', after routing, authentication and logging and just before the startup's 'OnBeforeEndpoints'. Steps use plain 'Add' so they accumulate, an exception now listed in the DI convention.

### 4.0.2

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 4.0.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 4.0.0

- **Breaking:** follows `Runtime.Web.Ui` (UI at the site root, renamed authentication paths); add a not-found page.

### 3.0.0

- Update dependencies for the current package release.

### 2.0.0

- The UI theme can follow the system preference automatically and respond to preference changes.
- refactor(MockServer.Ui): mount the UI with `MapToolkitUiBranch` and `UseToolkitUiStaticWebAssetsManifest` from `Anarchy.Toolkit.Runtime.Web.Ui` instead of its own static-asset loading, routing and antiforgery setup; behavior is unchanged.
- Update dependencies for the current package release.

### 1.0.0

- Renamed from `Anarchy.Toolkit.Web.MockServer.Ui`, whose last release was 2.1.0; the releases below were published under that name.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.

### 2.1.0

- Update the persistence-abstractions dependency.

### 2.0.1

- fix(Web): Support Windows paths and host architecture
- chore(build): Format package release notes property

### 2.0.0

- feat(automation): establish onboarding and layering conventions
- feat(telemetry)!: introduce provider-neutral application telemetry
- refactor(packages)!: restructure persistence and automation packages
- refactor(infrastructure.correlationid)!: decouple correlation scopes from Serilog
- refactor(core)!: reshape telemetry, event and health contracts
- fix(persistence)!: preserve unit-of-work transaction ownership
- refactor(telemetry)!: remove legacy APIs and simplify namespaces
- feat(automation)!: configure layering and bridge build telemetry
- refactor(telemetry)!: update consumers and samples
- docs(onboarding): align package guidance, skills, and architecture

### 1.0.0

- feat(Web.MockServer.Ui): add a browser UI for the mock server with expectations, requests, middlewares and live logs
