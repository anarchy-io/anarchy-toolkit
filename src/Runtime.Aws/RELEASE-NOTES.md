## Releases

### 2.5.0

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

### 2.4.1

- chore(deps): Upgrade the AWS SDK core and SQS packages
  > `AWSSDK.SQS` moves to 4.1.100.2 and `AWSSDK.Core` to 4.1.100.4, the version it requires. The core package is pinned for every AWS package, also those that only get it through others, so each of them is released with it.

### 2.4.0

- Uses the new opt-in AWS publishing and Secrets Manager cancellation APIs through its dependencies. Existing wrapper exceptions remain available.

### 2.3.0

- chore(deps): Upgrade the AWS SDK, IdentityModel and MySqlConnector dependencies
  > Moves AWSSDK.Core, KeyManagementService, SQS, SecretsManager and SimpleNotificationService to their latest 4.1.10x builds, the IdentityModel token packages to 8.26.0 and MySqlConnector to 3.1.0.
- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- feat(Runtime): Run process snapshot participants in order
  > `RunBeforeSnapshotAsync` and `RunAfterRestoreAsync` are the building blocks for hosts that support snapshots; a failing participant is logged and does not stop the others.
- feat(Runtime.Aws): Add an SQS entry point with partial batch failure and SnapStart hooks
  > `SqsLambdaJobEntryPointBase` handles each message in its correlation scope and reports only the failed ones; `NonRetryableMessageException` acknowledges a message that can never succeed. The event source mapping must enable ReportBatchItemFailures. FIFO order is not preserved after a failure unless the batch size is 1.
  >
  > `LambdaJobEntryPointBase` registers the SnapStart hooks that run the process snapshot participants. The package now references Infrastructure.Messaging.Aws.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- fix(Runtime): Run the remaining snapshot participants when one cannot be created or ordered
  > A constructor, factory or `Order` getter that threw skipped every participant, including the clean-up of the database pools before a snapshot and after a restore. Only the failing participant is now logged and skipped.

### 2.2.5

- chore(deps): Upgrade the AWS SDK and MSAL dependencies
  > AWSSDK.* is pinned to 4.1.100, which also pins the transitive AWSSDK.Core to the patched version, and Microsoft.Identity.Client moves to 4.94.0 to clear the reported vulnerabilities.
- chore(release): Bump the packages affected by the dependency upgrades and the toolkit changes
  > Automation is a minor bump for the removed make nuke alias and the updated generated text and skills, with its dependents; Infrastructure.Http.Msal and the AWS packages are patch bumps for the upgraded MSAL and AWS SDK dependencies.

### 2.2.4

- chore(NuGet): Update dependencies and move shared package metadata to the root props
  > Upgrades the AWS SDK, Systems Manager configuration and OpenTelemetry exporter versions, and folds the metadata of src/Directory.Build.props into the root Directory.Build.props.
- chore(release): Bump Automation and the AWS packages for the preset boilerplate overrides and dependency upgrades
  > Automation is a minor bump for the preset 'overwrite' and 'preserve' options, with its dependents; the AWS packages are patch bumps for the upgraded AWS SDK, Systems Manager and OpenTelemetry dependencies.

### 2.2.3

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

### 2.2.2

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 2.1.0

- `LambdaJobEntryPointBase.InvokeAsync` flushes buffered metrics after every invocation, after the heartbeat's end beat; a failed flush is logged, never thrown.

### 2.0.0

- Add Lambda job host context, invocation scopes and opt-in start/end heartbeat metrics.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Runtime)!: Add hosting health workers and UI extensibility

### 1.0.0

- Introduced the package with the AWS implementations extracted from its provider-neutral parent.
