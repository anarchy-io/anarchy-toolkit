## Releases

### 3.2.3

- chore(deps): Upgrade the AWS SDK and MSAL dependencies
  > AWSSDK.* is pinned to 4.1.100, which also pins the transitive AWSSDK.Core to the patched version, and Microsoft.Identity.Client moves to 4.94.0 to clear the reported vulnerabilities.
- chore(release): Bump the packages affected by the dependency upgrades and the toolkit changes
  > Automation is a minor bump for the removed make nuke alias and the updated generated text and skills, with its dependents; Infrastructure.Http.Msal and the AWS packages are patch bumps for the upgraded MSAL and AWS SDK dependencies.

### 3.2.2

- chore(NuGet): Update dependencies and move shared package metadata to the root props
  > Upgrades the AWS SDK, Systems Manager configuration and OpenTelemetry exporter versions, and folds the metadata of src/Directory.Build.props into the root Directory.Build.props.
- chore(release): Bump Automation and the AWS packages for the preset boilerplate overrides and dependency upgrades
  > Automation is a minor bump for the preset 'overwrite' and 'preserve' options, with its dependents; the AWS packages are patch bumps for the upgraded AWS SDK, Systems Manager and OpenTelemetry dependencies.

### 3.2.1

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

### 3.2.0

- feat(Runtime.Web): Let modules add REST middleware before the endpoints
  > 'AddToolkitRestPipelineStep' registers a step that 'UseToolkitMiddlewaresRest' applies, through 'UseToolkitRestPipelineSteps', after routing, authentication and logging and just before the startup's 'OnBeforeEndpoints'. Steps use plain 'Add' so they accumulate, an exception now listed in the DI convention.

### 3.1.3

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 3.1.2

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 3.1.1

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

- Add `AwsWebAppMultiTriggerEntryPointBase<T>`: REST, HTTP API 2.0 and ALB handlers over the same startup, one host per invoked trigger, and opt-in response streaming.
- Both entry points flush buffered metrics after every invocation; the trace id startup filter is registered once.
- Update dependencies for the current package release.

### 2.0.0

- Expose host configuration hooks for the existing Lambda web entry point.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Runtime)!: Add hosting health workers and UI extensibility
- build(solution): Register cache packages and update tooling

### 1.0.0

- Introduced the package with the AWS implementations extracted from its provider-neutral parent.
