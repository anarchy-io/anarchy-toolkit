## Releases

### 6.1.0

- fix(Infrastructure.Messaging.Aws): Deliver compressed message bodies exactly as published
  > Messages over the size limit were JSON-encoded before compression, so consumers received them quoted and escaped. The body is now compressed unchanged. **Consumers that decode the body a second time to work around this must stop.** `AwsCloudEventMapper` still reads the old encoding.
  >
  > Compressed messages were also sent with an empty body, which AWS does not accept. They now carry the SHA-256 of the original body: a constant would make content-based deduplication on FIFO destinations drop distinct messages. Oversized CloudEvents are therefore sent compressed instead of failing with `AwsCloudEventEmptyBodyException`.
- feat(Infrastructure.Messaging.Aws): Fail a batch publish when AWS rejects entries
  > AWS can answer a batch request successfully and still reject some entries. Those were counted as published, so outbox relays marked lost messages as sent. **A batch publish that used to complete silently now throws** `MessageBatchPublishException`, whose inner `MessageBatchEntriesRejectedException` lists the index, code and message of each rejected entry.
  >
  > Only the rejected entries count as failed. The after-chunk callback receives `false` for a partly rejected chunk, so publishing it again redelivers the accepted messages: consumers must tolerate duplicates.
- chore(release): Bump the dependents of the AWS messaging package
  > `Runtime.Aws` and `Testing.Aws` depend on `Infrastructure.Messaging.Aws` 4.5.0. `Automation.Build.Cli` writes the version of `Runtime.Aws` into the projects it generates, so they get the messaging fixes too.

### 6.0.1

- chore(deps): Upgrade the AWS SDK core and SQS packages
  > `AWSSDK.SQS` moves to 4.1.100.2 and `AWSSDK.Core` to 4.1.100.4, the version it requires. The core package is pinned for every AWS package, also those that only get it through others, so each of them is released with it.

### 6.0.0

- **Breaking:** `AwsMessageBrokerHelper` now uses `Aws.EndpointSqs` for SQS; set it explicitly when the services use different endpoints. `SqsHelper` selects exact queue names and may reuse a cached URL on repeated calls. Isolate fixture processes when recreating a queue at a different URL.
- `SqsMessageFixture` computes the lowercase MD5 from the exact emitted UTF-8 body.

### 5.4.0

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
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.

### 5.3.3

- chore(deps): Upgrade the AWS SDK and MSAL dependencies
  > AWSSDK.* is pinned to 4.1.100, which also pins the transitive AWSSDK.Core to the patched version, and Microsoft.Identity.Client moves to 4.94.0 to clear the reported vulnerabilities.
- chore(release): Bump the packages affected by the dependency upgrades and the toolkit changes
  > Automation is a minor bump for the removed make nuke alias and the updated generated text and skills, with its dependents; Infrastructure.Http.Msal and the AWS packages are patch bumps for the upgraded MSAL and AWS SDK dependencies.

### 5.3.2

- chore(NuGet): Update dependencies and move shared package metadata to the root props
  > Upgrades the AWS SDK, Systems Manager configuration and OpenTelemetry exporter versions, and folds the metadata of src/Directory.Build.props into the root Directory.Build.props.
- chore(release): Bump Automation and the AWS packages for the preset boilerplate overrides and dependency upgrades
  > Automation is a minor bump for the preset 'overwrite' and 'preserve' options, with its dependents; the AWS packages are patch bumps for the upgraded AWS SDK, Systems Manager and OpenTelemetry dependencies.

### 5.3.1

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

### 5.3.0

- build: Treat warnings as errors by default in this repository
  > The root 'Directory.Build.props' now sets `TreatWarningsAsErrors` to `true`, so contributor commands no longer pass the flag.
- feat(Testing): Add reusable host and HTTP test fakes
  > Add configurable host-environment creation, a host-lifetime fake, and a delegate HTTP handler to the existing base kit without adding provider SDK dependencies. Move the generic TestCaseBase<TAppSettings> declaration into its own file and migrate matching worker, environment and HTTP handler setups.
- feat(Testing.Aws): Add SNS and SQS client mockers
  > Extend the existing AWS test kit with request-capturing, callback-configurable SNS/SQS client mockers for unit tests. Migrate publisher tests to use them while keeping AWS/Moto integration helpers and delivery guarantees separate.

### 5.2.3

- build(deps): Upgrade Dapper and xUnit
  > Upgrades Dapper to 2.1.100, removing the 2.1.79 pin, and xUnit v3 to 4.0.4 with its Visual Studio runner at 4.0.2.
- chore(release): Bump packages depending on Dapper and xUnit

### 5.2.2

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 5.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 5.2.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 5.1.0

- Update dependencies for the current package release.

### 5.0.0

- Update AWS testing helpers to use configurable service clients.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Testing): Extend mock server and AWS test helpers

### 4.0.0

- **Breaking:** the Lambda context fixture moves to `Fixture/Amazon/Lambda/` and the SQS helpers to `Helpers/MessageBroker/`, with matching namespaces.
- **Breaking:** depends on the new major versions of `Testing`.

### 3.0.0

- Update dependencies for the broker-neutral message contracts and AWS CloudEvents mapping.

### 2.0.1

- chore(build): Format package release notes property

### 2.0.0

- feat(automation): establish onboarding and layering conventions
- feat(telemetry)!: introduce provider-neutral application telemetry
- refactor(packages)!: restructure persistence and automation packages
- refactor(infrastructure.correlationid)!: decouple correlation scopes from Serilog
- refactor(core)!: reshape telemetry, event and health contracts
- refactor(telemetry)!: remove legacy APIs and simplify namespaces

### 1.1.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.1.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1

### 1.0.7

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.0.6

- refactor(src): clean up code style across library packages
- chore(deps): update AWS SDK, Lambda ASP.NET Core server and MySqlConnector packages

### 1.0.5

- chore(deps): update AWS SDK packages

### 1.0.3

- build: migrate local automation to build tooling

### 1.0.2

- docs: expand package guides and release histories
- chore(deps): update AWS, Polly, and xUnit packages

### 1.0.1

- Added a package-specific NuGet README.

### 1.0.0

- Introduced AWS messaging test helpers, SQS helpers and an SQS message fixture.
