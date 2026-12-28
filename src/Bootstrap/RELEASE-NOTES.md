## Releases

### 2.3.0

- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- docs(Bootstrap): Use ModuleLibBootstrap instead of its obsolete name
  > The guides, package documentation and agent skills still recommended `ModuleLibConfiguration`, which only remains for compatibility.

### 2.2.2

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

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Rename `ModuleLibConfiguration` to `ModuleLibBootstrap`; `ModuleLibConfiguration` remains as an obsolete subclass.

### 2.1.0

- Add `AddLocalSecretManagementFallback(environment)` and `AddApplicationContext()`, the registrations `ModuleLibConfiguration` and `ModuleTelemetry` make on their own, as public building blocks.

### 2.0.0

- **Breaking:** unknown environment names are remote by default; configure custom local names before environment evaluation, or attach a policy to a host.
- **Breaking:** `IsLocal()`/`IsRemote()` use a process-wide policy configured once through `AppEnvironments.Configure`, overridable per host environment with `AppEnvironments.Attach`; only `Development` and `Local` are local by default (`Development` always is), and custom or unknown names are now remote. Adds `AppEnvironments.Local`, `AppEnvironmentOptions` and `AppEnvironmentsAlreadyEvaluatedException`. For custom names that are not opted in: `Runtime.Web` uses remote authentication instead of unsigned local JWTs and no developer exception page, `Runtime.Web.Swagger` changes its base URI and UI environment selector, and `Bootstrap.Aws` loads SSM parameters.
- Update dependencies for the current package release.

### 1.0.0

- Renamed from `Anarchy.Toolkit.Configuration`, whose last release was 2.0.1; the releases below were published under that name.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- KMS and Secrets Manager secrets, the Parameter Store source, the AWS settings and the X-Ray trace id move to the opt-in `Anarchy.Toolkit.Bootstrap.Aws`; `ModuleLibConfiguration` no longer registers KMS (opt in with `WithSecretManagement(new ModuleAwsSecretManagement())`), and `IApplicationContext.AmazonTraceId` becomes `IAmazonRequestContext`.
- Drops the unused Microsoft.Identity.Client reference.

### 2.0.1

- chore(build): Format package release notes property

### 2.0.0

- Register the provider-neutral telemetry through `ModuleTelemetry`, extensible with a `ModuleTelemetryBase`, and preserve application logging providers.
- Removed the Serilog-based observer bootstrap (`ModuleObservability`, `ObserverFactory`, `ObservabilityOptions`, `ConsoleMeasurer`) and its Serilog enrichers; the structured-exception enricher moved to `Infrastructure.Telemetry.Serilog`.
- `ApplicationContext` and `AmazonRequestContext` moved to the `Anarchy.Toolkit.Configuration.Telemetry` namespace.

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

- Introduced application settings, configuration and secret management, observability setup and the AppRunner host helper.
