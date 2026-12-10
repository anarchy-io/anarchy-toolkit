## Releases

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

### 3.1.2

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 3.1.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 3.1.0

- Add `WebAppEntryPoint.Run`, the single entry point that runs the container host when `RUNTIME_HOST` is `container` and the local host otherwise, with an overload taking host-builder hooks and configuration sources, and `IsContainerHost`.

### 3.0.0

- **Breaking:** outside local environments, `ExceptionMiddleware` redacts error bodies to the final exception type and a generic message. `ExceptionHandlingOptions.IncludeExceptionDetails` restores the details; `UseProblemDetails` switches to RFC 9457 bodies.
- Add `IExceptionResponseMapper` (default `DefaultExceptionResponseMapper`, same status codes as before), `RequestLoggingOptions.Enabled`, the `OnAfterRouting` / `OnBeforeEndpoints` pipeline hooks and `ConfigureFrameworkServices`.
- Add `ToolkitJwtOptions` (authority, issuers, audiences, scheme, events, explicit unsigned-token opt-in), and `AddToolkitJwtAuthentication` / `AddToolkitLocalAuthentication`; `AddToolkitAuthentication` keeps its defaults.
- Make the REST pipeline and host steps public building blocks (`UseToolkitMiddlewaresRest`, `UseToolkitLogging`, `UseToolkitExceptionHandling`, `AddToolkitControllers`, `CreateWebHostBuilder`, `CreateContainerBuilder`, `UseToolkitForwardedHeaders`, ...).

### 2.0.0

- **Breaking:** health endpoints use middleware and scoped `IEnumerable<IHealthCheck>`; the old health controller is no longer discovered as an MVC controller. Remote health responses redact exception details by default.
- Add web and container host options and host-builder hooks.
- Update dependencies for the current package release.

### 1.0.0

- Renamed from `Anarchy.Toolkit.Web`, whose last release was 2.1.0; the releases below were published under that name.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- Lambda hosting moves to the opt-in `Anarchy.Toolkit.Runtime.Web.Aws` (with `UseAmazonTraceId()`), and Swagger to `Anarchy.Toolkit.Runtime.Web.Swagger` (`AddToolkitSwagger`).
- REST APIs no longer require `IAuthServiceAppSettings`: authentication and the OAuth2 scheme turn on when the settings implement it, and scopes are checked by the toolkit's own `RequireScope` (accepting `scope` and `scp` claims) instead of IdentityServer4.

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

### 1.2.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.2.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1
- feat(Web): serve OpenAPI 3.2 and theme Swagger UI with a light and dark Anarchy theme

### 1.0.8

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.0.7

- `Microsoft.OpenApi` updated to 2.13.0 and `System.Security.Cryptography.*` aligned with the .NET 10 LTS (10.0.15, down from 11.0.0).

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

- Introduced API hosting, controller and middleware infrastructure, authentication, Swagger and Lambda hosting helpers.
