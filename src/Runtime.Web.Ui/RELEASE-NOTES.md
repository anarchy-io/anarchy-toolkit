## Releases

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

- **Breaking:** the UI is served at the site root and its endpoints under `/__backend` (`UiRoutingOptions.UiRoutePrefix` defaults to empty, `EndpointRoutePrefix` to `__backend`).
- **Breaking:** `UiAuthenticationOptions.HomePath`, `LoginPath`, `LoginEndpointPath` and `LogoutPath` become `PathFrontendRoot`, `PathFrontendLogin`, `PathBackendRoot`, `PathBackendLogin` and `PathBackendLogout`; a path without a leading `/` is relative to its root. Upgrading: move pages from `/ui/...` to the root (or set the prefixes back) and rename the options.

### 2.0.0

- The shared theme control supports auto, light and dark modes and follows live system preference changes in auto mode.
- fix(Ui): `UiWebAppStartupBase` maps the static assets (`MapStaticAssets`) after `ConfigureUiEndpoints` unless it already did, so scaffolded UIs serve `_framework/blazor.web.js` instead of a 404 on .NET 10.
- feat(Ui): `UiWebAppStartupBase` maps the static assets through the new `MapToolkitUiStaticAssets` (opt out with `MapsStaticAssets => false`) and logs the startup information (`LogStartupInformation`, now idempotent and only when `AppTelemetry` is registered; opt out with `LogsStartupInformation => false`), so startups no longer call `MapStaticAssets()` or `LogStartupInformation` themselves.
- feat(Ui): add `MapToolkitUiComponents<TApp>()` (interactive-server Razor components), `MapToolkitUiBranch<TApp>(path, UiBranchOptions)` (a UI under a sub-path: trailing-slash redirect, isolated routes, static files, antiforgery, static assets; each opt-out through `UiBranchOptions`) and `IWebHostBuilder.UseToolkitUiStaticWebAssetsManifest` (fall back to a UI package's runtime manifest).
- Update dependencies for the current package release.

### 1.0.0

- Renamed from `Anarchy.Toolkit.Web.Ui`, whose last release was 3.1.0; the releases below were published under that name.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.

### 3.1.0

- Update the persistence-abstractions dependency.

### 3.0.1

- fix(Web): Support Windows paths and host architecture
- chore(build): Format package release notes property

### 3.0.0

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

### 2.0.0

- refactor(Web.Ui)!: make the cookie session an opt-in add-on and allow UIs without a startup base

### 1.2.2

- fix(Web.Ui): serve static web assets of unpublished builds outside Development

### 1.2.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata

### 1.2.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1
- feat(Web): serve OpenAPI 3.2 and theme Swagger UI with a light and dark Anarchy theme
- feat(Web.Ui): align the UI theme with the documentation and add dark mode

### 1.0.8

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.0.7

- References `Anarchy.Toolkit.Web` 1.0.7, aligned with the .NET 10 LTS.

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

- Introduced Blazor UI hosting, session handling, presentation services, HTTP client infrastructure and reusable components.
