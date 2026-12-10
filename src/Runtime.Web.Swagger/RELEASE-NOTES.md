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

- Follows `Runtime.Web` 3.1.0 and `Bootstrap` 2.2.0.

### 3.0.0

- `AddToolkitSwagger(..., addToPipeline: false)` lets the application place `UseToolkitSwagger` itself; the startup filter is registered once and `UseToolkitSwagger` never adds Swagger twice. Its steps are public blocks.
- Update dependencies for the current package release.

### 2.0.0

- Add Swagger configuration options and a three-state theme control that reuses the built-in toggle.
- The theme's header bar stays dark in light mode too, and shows the same logo (`images/logo-dark.png`, white text) in both modes; `SwaggerThemeOptions.DarkLogo` now defaults to none.
- The theme follows the system light/dark preference by default; a three-state header control (auto, light, dark) replaces Swagger UI's two-state toggle and remembers an explicit choice.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Runtime)!: Add hosting health workers and UI extensibility
- build(solution): Register cache packages and update tooling

### 1.0.0

- Introduced the package with the Swagger/OpenAPI generation, Swagger UI and theme extracted from `Anarchy.Toolkit.Runtime.Web`.
