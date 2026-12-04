## Releases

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
