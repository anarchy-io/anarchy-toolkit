## Releases

### 4.2.1

- chore(deps): Upgrade the AWS SDK core and SQS packages
  > `AWSSDK.SQS` moves to 4.1.100.2 and `AWSSDK.Core` to 4.1.100.4, the version it requires. The core package is pinned for every AWS package, also those that only get it through others, so each of them is released with it.

### 4.2.0

- feat(Infrastructure.Http): Add an opt-in outgoing header handler
  > `AddOutgoingHeader` forwards an ambient value on the clients that register it, for hosts without an `HttpContext`. The value is read on every send; null, blank and control-character values are skipped, a header the request already has is kept, and an added header is removed after the send so a retry reads the value again.
- docs(Runtime.Web.Aws): Describe the scaffolded streaming entry point
  > Streaming applies to the whole function, so the buffered and streaming classes deploy as separate functions from one assembly. Existing applications get the same result by removing `sealed` and adding the subclass.
- chore(release): Bump the dependents of Infrastructure.Http
  > Minor bumps for the packages that depend on `Infrastructure.Http`, directly or through `Runtime.Web`, which gains the outgoing header handler.

### 4.1.0

- Use `InvokeEnrichedAsync` for available multi-value headers, cookies, encoding flag, and decoded body. Use `TestEndpointPreservingPayloadAsync` when comparing native and Lambda requests that need exact payloads.
- Existing invocation and translator entry points keep their original response shape and text request projection.

### 4.0.0

- **Breaking:** depends on `Anarchy.Toolkit.Runtime.Web` 4.0.0, which replaces the request log's `Path` property with `Route`; see its release notes.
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
- feat(Runtime): Run process snapshot participants in order
  > `RunBeforeSnapshotAsync` and `RunAfterRestoreAsync` are the building blocks for hosts that support snapshots; a failing participant is logged and does not stop the others.
- fix(Runtime.Web): Keep collection items out of validation logs
  > `ModelStateValidationException` prints every collection as its number of items, so list contents no longer reach the logs. It also no longer throws when the invalid model is itself a list or a string, which turned a bad request into a server error.
- feat(Runtime.Web): Measure failed and cold requests, and log route patterns
  > Requests that throw are now measured, tagged 500 unless the response had started; request methods are bounded; and the first request to each action is tagged `cold_start` and records `jit_time`.
  >
  > The finish log carries the matched route pattern instead of the requested path, which can hold identifiers or secrets: its property is now `Route` instead of `Path`, so update log queries that use it.
- feat(Runtime.Web.Aws): Run process snapshot participants with Lambda SnapStart
  > Both entry points register the hooks once. The multi-trigger one builds the host of the deployed handler before the snapshot, because it otherwise builds hosts on the first request, after a restore.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- fix(Runtime): Run the remaining snapshot participants when one cannot be created or ordered
  > A constructor, factory or `Order` getter that threw skipped every participant, including the clean-up of the database pools before a snapshot and after a restore. Only the failing participant is now logged and skipped.

### 3.4.3

- chore(deps): Upgrade the AWS SDK and MSAL dependencies
  > AWSSDK.* is pinned to 4.1.100, which also pins the transitive AWSSDK.Core to the patched version, and Microsoft.Identity.Client moves to 4.94.0 to clear the reported vulnerabilities.
- chore(release): Bump the packages affected by the dependency upgrades and the toolkit changes
  > Automation is a minor bump for the removed make nuke alias and the updated generated text and skills, with its dependents; Infrastructure.Http.Msal and the AWS packages are patch bumps for the upgraded MSAL and AWS SDK dependencies.

### 3.4.2

- chore(NuGet): Update dependencies and move shared package metadata to the root props
  > Upgrades the AWS SDK, Systems Manager configuration and OpenTelemetry exporter versions, and folds the metadata of src/Directory.Build.props into the root Directory.Build.props.
- chore(release): Bump Automation and the AWS packages for the preset boilerplate overrides and dependency upgrades
  > Automation is a minor bump for the preset 'overwrite' and 'preserve' options, with its dependents; the AWS packages are patch bumps for the upgraded AWS SDK, Systems Manager and OpenTelemetry dependencies.

### 3.4.1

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

### 3.4.0

- feat(Runtime.Web): Let modules add REST middleware before the endpoints
  > 'AddToolkitRestPipelineStep' registers a step that 'UseToolkitMiddlewaresRest' applies, through 'UseToolkitRestPipelineSteps', after routing, authentication and logging and just before the startup's 'OnBeforeEndpoints'. Steps use plain 'Add' so they accumulate, an exception now listed in the DI convention.

### 3.3.0

- build: Treat warnings as errors by default in this repository
  > The root 'Directory.Build.props' now sets `TreatWarningsAsErrors` to `true`, so contributor commands no longer pass the flag.
- feat(Testing): Add reusable host and HTTP test fakes
  > Add configurable host-environment creation, a host-lifetime fake, and a delegate HTTP handler to the existing base kit without adding provider SDK dependencies. Move the generic TestCaseBase<TAppSettings> declaration into its own file and migrate matching worker, environment and HTTP handler setups.
- chore(Testing.Runtime.Web): Remove unused hosting import

### 3.2.3

- build(deps): Upgrade Dapper and xUnit
  > Upgrades Dapper to 2.1.100, removing the 2.1.79 pin, and xUnit v3 to 4.0.4 with its Visual Studio runner at 4.0.2.
- chore(release): Bump packages depending on Dapper and xUnit

### 3.2.2

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 3.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 3.2.0

- feat(Automation)!: Scaffold test suites, single-app prefix layouts and multi-trigger Lambda APIs
  > - `anarchy-toolkit scaffold tests <kind> --for <project>` adds a source project reference and its mirrored test folder; generated web applications get dependency-injection tests.
  > - Prefix single-app bootstraps generate one `Apps.<name>` project without a separate Runtime library; `tests/Common` references it, or the outermost library.
  > - API Lambda handlers serve REST API, HTTP API v2 and Application Load Balancer triggers; entry points add the Systems Manager Parameter Store once when they reference `Bootstrap.Aws`.
  > - Worker correlation options, shared auth settings for web applications only, and release notes that render commit bodies as blockquotes.
  >
  > BREAKING CHANGE: generated Lambda handler names and the container Parameter Store configuration differ from earlier scaffolds.

### 3.1.0

- Follows `Runtime.Web` 3.1.0 and `Bootstrap` 2.2.0.

### 3.0.0

- Add HTTP API 2.0 and ALB request builders, `InvokeAsync(request, LambdaTrigger)` and a trigger-aware `TestEndpointLambdaAsync`.
- The REST and HTTP API 2.0 request builders set the request context's domain name, as API Gateway does, so the Lambda host no longer warns about it.
- Update dependencies for the current package release.

### 2.0.0

- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Runtime)!: Add hosting health workers and UI extensibility
- feat(Testing): Extend mock server and AWS test helpers
- build(solution): Register cache packages and update tooling

### 1.0.0

- Introduced the package with the AWS implementations extracted from its provider-neutral parent.
