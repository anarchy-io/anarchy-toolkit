## Releases

### 4.5.0

- fix(Infrastructure.Messaging.Aws): Deliver compressed message bodies exactly as published
  > Messages over the size limit were JSON-encoded before compression, so consumers received them quoted and escaped. The body is now compressed unchanged. **Consumers that decode the body a second time to work around this must stop.** `AwsCloudEventMapper` still reads the old encoding.
  >
  > Compressed messages were also sent with an empty body, which AWS does not accept. They now carry the SHA-256 of the original body: a constant would make content-based deduplication on FIFO destinations drop distinct messages. Oversized CloudEvents are therefore sent compressed instead of failing with `AwsCloudEventEmptyBodyException`.
- feat(Infrastructure.Messaging.Aws): Fail a batch publish when AWS rejects entries
  > AWS can answer a batch request successfully and still reject some entries. Those were counted as published, so outbox relays marked lost messages as sent. **A batch publish that used to complete silently now throws** `MessageBatchPublishException`, whose inner `MessageBatchEntriesRejectedException` lists the index, code and message of each rejected entry.
  >
  > Only the rejected entries count as failed. The after-chunk callback receives `false` for a partly rejected chunk, so publishing it again redelivers the accepted messages: consumers must tolerate duplicates.

### 4.4.1

- chore(deps): Upgrade the AWS SDK core and SQS packages
  > `AWSSDK.SQS` moves to 4.1.100.2 and `AWSSDK.Core` to 4.1.100.4, the version it requires. The core package is pinned for every AWS package, also those that only get it through others, so each of them is released with it.

### 4.4.0

- Report each completed chunk once and keep send counts independent of callback failures. `PublishAsync` keeps the caller token and broker wrapper exceptions; a callback-only failure reports zero failed messages.
- Use `PublishWithDistinctCallbackErrorsAsync` for an uncancelled completion token and a separate callback-only exception, or `PublishWithCancellationAsync` to propagate caller cancellation from a single send.

### 4.3.0

- chore(deps): Upgrade the AWS SDK, IdentityModel and MySqlConnector dependencies
  > Moves AWSSDK.Core, KeyManagementService, SQS, SecretsManager and SimpleNotificationService to their latest 4.1.10x builds, the IdentityModel token packages to 8.26.0 and MySqlConnector to 3.1.0.
- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.

### 4.2.5

- chore(deps): Upgrade the AWS SDK and MSAL dependencies
  > AWSSDK.* is pinned to 4.1.100, which also pins the transitive AWSSDK.Core to the patched version, and Microsoft.Identity.Client moves to 4.94.0 to clear the reported vulnerabilities.
- chore(release): Bump the packages affected by the dependency upgrades and the toolkit changes
  > Automation is a minor bump for the removed make nuke alias and the updated generated text and skills, with its dependents; Infrastructure.Http.Msal and the AWS packages are patch bumps for the upgraded MSAL and AWS SDK dependencies.

### 4.2.4

- chore(NuGet): Update dependencies and move shared package metadata to the root props
  > Upgrades the AWS SDK, Systems Manager configuration and OpenTelemetry exporter versions, and folds the metadata of src/Directory.Build.props into the root Directory.Build.props.
- chore(release): Bump Automation and the AWS packages for the preset boilerplate overrides and dependency upgrades
  > Automation is a minor bump for the preset 'overwrite' and 'preserve' options, with its dependents; the AWS packages are patch bumps for the upgraded AWS SDK, Systems Manager and OpenTelemetry dependencies.

### 4.2.3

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

### 4.2.2

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 4.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 4.2.0

- `CorrelationMessageEnricher` and `AddCorrelationMessageEnricher()` moved to `Infrastructure.CorrelationId`; the types here are `[Obsolete]` forwarders, kept for one major.

### 4.1.0

- Add outbound correlation enrichers, configurable messaging options and injectable AWS clients; calculate message size after enrichment.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams

### 4.0.0

- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- **Breaking:** depends on the new major versions of `Core` and `Core.Messaging.Abstractions`.

### 3.0.0

- Add structured CloudEvents conversion for SQS messages, SNS notifications, and publish requests, with broker context kept separate.
- Adopt the broker-neutral inbound reference contract.

### 2.0.1

- chore(build): Format package release notes property

### 2.0.0

- Route publisher logs and metrics through the host's `AppTelemetry` instead of `Observer`.
- Added `InboundMessage.BeginCorrelationScope(logger)`, the consumer entry point that opens a provider-neutral correlation scope from a mapped message's attributes.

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

- Introduced SNS and SQS publishers, request builders, optional payload compression, inbound mapping and dependency-injection modules.
