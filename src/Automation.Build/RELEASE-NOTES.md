## Releases

### 9.3.0

- feat(Automation): Generate test projects that run their tests
  > Bootstrapped test projects got their test packages only through the common project, so the build did not detect them and the first tests added never ran, with a green target. Each one now references `xunit.v3` itself, with `<OutputType>Exe</OutputType>`, and an `AllowNoTests` target that lets the test targets succeed while it is empty; remove that target once the project has tests.
  >
  > Existing solutions are not changed: in each test project they already have, set `<OutputType>Exe</OutputType>` and add `<PackageReference Include="xunit.v3" />`, with its version in `Directory.Packages.props`.
- feat(Automation.Build): Name the test projects a test target skips
  > The test targets, the mock-server ones included, now warn about the projects of their kind that do not reference a test runner package themselves, and say how to fix them. The build still succeeds. Set `<IsTestProject>false</IsTestProject>` in a project that holds no tests to silence the warning.
- docs(Automation): Explain what makes a project run as a test project
  > The testing convention, ADRs 0008 and 0013 and the build and pitfalls guides state that a test project declares its own runner, and what ignoring exit code 8 also lets through. The `anarchy-develop` skill tells agents to declare the runner and to check that the first test of a project ran.

### 9.2.0

- feat(Automation): Generate an opt-in response-streaming Lambda entry point
  > `ApplicationSpec.ResponseStreaming` adds `EntryPointLambdaStreaming`, a subclass of the generated `EntryPointLambda`, so preset hooks and configuration sources are inherited instead of copied. It requires `ApiLambda`; without the option the generated files are unchanged.

### 9.1.0

- Launch background mock servers on Windows and verify process identity before signaling. Linux checks use the boot ID and process start ticks across invocations.
- **Upgrade note:** Stop any running server started by a build that uses PID-only state with that build before upgrading. The new build will not signal a PID it cannot verify; restart after upgrading to write verified state.
- Run the formatter against the selected solution and use the updated Make forwarding, preset handling and Serilog metric flush support.

### 9.0.0

- **Breaking:** bootstrap and boilerplate synchronization no longer create `banner-compact.sh` and `banner-wide.sh` when the solution preserves or replaces `scripts/console/banner.sh`. If your own banner calls them, copy both from the packaged boilerplate (`anarchy-toolkit boilerplate show <path>`).
- **Breaking:** the `INSTALL_TOOL` variable of `make upgrade_dependencies` and the `--dependency-install-tool` parameter (`DependencyInstallTool`), already ignored, are removed. Drop them from scripts and pipelines, and run `make boilerplate_sync` to update the make target.
- **Breaking:** the obsolete `ConversionExtensions` and `ProjectExtensions` in `Anarchy.Toolkit.Automation.Build.Extensions.Fallout.*` are removed. Use `Anarchy.Toolkit.Automation.Build.Extensions.Common` and `Anarchy.Toolkit.Automation.Build.Extensions.Solutions`: only the `using` changes.
- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- feat(Automation): Refresh the README map on demand, leave out unused companions and accept blank exemptions
  > `SolutionGuideFiles.SyncReadmeMap` tells apart an updated, unchanged, missing or unmarked README and supports a dry run. Synchronization and bootstrap no longer create the banner variants when the solution keeps its own `banner.sh`, the only file using them.
  >
  > A blank RELEASE_EXEMPT, as CI variables often are, means no exemptions instead of failing; malformed lists still fail.
- feat(Automation.Build): Add the SyncReadmeMap target and accept blank release exemptions
  > `make readme_map_sync` regenerates the project map of the root README for projects added by hand, with DRY_RUN=true to preview it. `GenerateLocalRelease` treats a blank exemption as none.
- docs: Describe the new telemetry, snapshot, web and boilerplate behaviour
  > Also records that NuGet advisories stay warnings under make compile, verified on a bootstrapped solution.
- fix(deps): Pin YamlDotNet to clear a vulnerability brought by Docfx
  > Docfx.App 2.82.0, the latest version, brings YamlDotNet 18.1.0 into Automation.Build, where deeply nested YAML can exhaust the stack (GHSA-r5w3-c3gf-w53h). The pin can be dropped once Docfx.App and Fallout.Common resolve to 18.1.2 or later.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.

### 8.8.0

- chore(deps): Upgrade the AWS SDK and MSAL dependencies
  > AWSSDK.* is pinned to 4.1.100, which also pins the transitive AWSSDK.Core to the patched version, and Microsoft.Identity.Client moves to 4.94.0 to clear the reported vulnerabilities.
- docs: Document the toolkit's limits, preset overrides, advisories and shared mocks
  > State that deployment, infrastructure as code and deployed-environment tests are outside the toolkit, explain how presets use boilerplate overwrite and preserve, finish the NuGet advisory guidance for existing solutions and presets, and add a guide section on sharing mocks across solutions. The skills and their synced references carry the same guidance.
- refactor(Automation): Remove the make nuke compatibility alias
  > make anarchy is the only entry point to the build project. The alias, its help text, the end-to-end assertions and the documentation and skill references to it are removed, and the build launcher no longer prints blank lines around its environment messages.
- docs(Automation): Drop the build engine branding from generated text and skills
  > The dependency map page, the build host README template, the package README and the distributed skills no longer say the build is powered by a specific engine. The anarchy-adopt skill explains that Anarchy builds are fully compatible with Fallout and mostly with NUKE targets.
- docs(Automation.Build): Note the build engine and its NUKE compatibility
  > The README states that the components run on Fallout, the continuation of NUKE, and describes the compatibility with each; the package description no longer carries the engine's name.
- chore(release): Bump the packages affected by the dependency upgrades and the toolkit changes
  > Automation is a minor bump for the removed make nuke alias and the updated generated text and skills, with its dependents; Infrastructure.Http.Msal and the AWS packages are patch bumps for the upgraded MSAL and AWS SDK dependencies.

### 8.7.0

- chore(NuGet): Update dependencies and move shared package metadata to the root props
  > Upgrades the AWS SDK, Systems Manager configuration and OpenTelemetry exporter versions, and folds the metadata of src/Directory.Build.props into the root Directory.Build.props.
- feat(Automation): Let presets overwrite and preserve boilerplate files
  > A preset boilerplate entry can set 'overwrite' to replace a packaged file such as 'scripts/console/banner.sh', and boilerplate synchronization then leaves it alone by reading the saved presets. A preset can also list 'preserve' paths, which bootstrap adds to 'boilerplate.preserve' when not already listed.
- docs(Automation): Explain the namespace prefix and root namespace in the agent skills
- chore(release): Bump Automation and the AWS packages for the preset boilerplate overrides and dependency upgrades
  > Automation is a minor bump for the preset 'overwrite' and 'preserve' options, with its dependents; the AWS packages are patch bumps for the upgraded AWS SDK, Systems Manager and OpenTelemetry dependencies.

### 8.6.0

- chore(build): Keep NuGet advisories as warnings in this repository
  > NU1901-NU1904 are listed in WarningsNotAsErrors so a newly reported advisory cannot turn TreatWarningsAsErrors into a build failure on an otherwise unchanged commit.
- feat(Automation): Add generated-solution defaults, preset hooks and an extensions preference
  > New solutions keep NuGet advisories (NU1901-NU1904) as warnings, import an optional
  > Directory.Build.local.props, and Lambda projects declare AWSProjectType. The Makefile
  > managed block includes scripts/make/extra/*.mk, which make help lists, so a preset can
  > ship props and make targets through its boilerplate list. .anarchy-toolkit.json accepts
  > a free-form extensions section keyed by package id that config show|set|unset handle.
- feat(Testing.Automation): Rename the preset run to verification and add health paths
  > The run is local (bootstrap, scaffold, layering check, build, health probe against a
  > fake Parameter Store), so PresetAcceptance* and AcceptanceHostKind become
  > PresetVerification* and PresetHostKind; the published names stay as [Obsolete]
  > wrappers. The run creates a missing Root, probes AdditionalHealthPaths on every host
  > and passes PORT to the container API like the job.
- chore(release): Bump Automation.Build and Automation.Build.Cli for the Automation change
  > Both depend on Anarchy.Toolkit.Automation, which gains new template content and a
  > preferences section, so they release a minor version by cascade.
- fix(Automation): Size the boilerplate banner and title from the terminal's columns
  > banner.sh and title.sh read the width with stty size on /dev/tty, so they follow the
  > real terminal even when stdout is piped, fall back to 40 columns without a terminal and
  > stay silent when there is none. Narrow terminals get the red title bar.
- chore(deps): Upgrade outdated NuGet dependencies
  > Moves the AWS SDK, Microsoft.Extensions/ASP.NET Core (10.0.16), NuGet client libraries,
  > System.Security.Cryptography and the test SDK to their latest versions; the
  > Mvc.NewtonsoftJson advisory is cleared.
- chore(release): Bump packages affected by the dependency upgrade
  > Patch bumps for every package whose dependencies were upgraded, with their dependents.
  > Automation, Automation.Build, Automation.Build.Cli and Testing.Automation keep the minor
  > versions already planned on this branch.

### 8.5.0

- feat(Automation): Lint-clean generated code, implied-interface pruning, symlink-safe presets and managed boilerplate blocks
  > Generated C# now sorts its leading using block at render time and fixes brace placement, so a scaffolded solution passes 'dotnet format --verify-no-changes' for any root namespace. The generated 'Build.cs' drops interfaces another listed interface implies, using a map checked against Automation.Build by reflection. Library names may be dotted ('NameRules.IsValidLibraryName'), keeping every name valid today.
  >
  > A shared 'PhysicalPath' resolver replaces four private symlink resolvers, and saved preset references are computed and loaded against the physical solution root. Every non-skill boilerplate file now carries a managed block, so upgrades merge the block instead of replacing the file.
- docs(Automation.Build): Describe the single solution-wide format run of Lint and LintFix
  > A solution-level 'dotnet format' already loads every listed project, including the build host that no solution configuration builds, so no separate call is needed. The README lists the newly managed boilerplate files.
- feat(Runtime.Web): Let modules add REST middleware before the endpoints
  > 'AddToolkitRestPipelineStep' registers a step that 'UseToolkitMiddlewaresRest' applies, through 'UseToolkitRestPipelineSteps', after routing, authentication and logging and just before the startup's 'OnBeforeEndpoints'. Steps use plain 'Add' so they accumulate, an exception now listed in the DI convention.
- feat(Testing.Automation): Add a reusable preset acceptance run
  > Adopters can prove a company preset the way the Toolkit proves its sample: bootstrap, scaffold every host kind, check layering, build and probe health against a fake Parameter Store. The Toolkit's 'PresetAcceptanceTest' now runs on the kit, and its default-preset scenario also verifies that the generated solution passes 'dotnet format'.

### 8.4.0

- fix(automation): Avoid reading 'IsWindows' in Windows PowerShell
  > Windows PowerShell 5.1 does not define `$IsWindows`, and the launcher's strict mode made reading it fail. The Desktop edition check now runs first and short-circuits.
- feat(automation): Treat warnings as errors in bootstrapped solutions
  > The generated 'Directory.Build.props' now sets `TreatWarningsAsErrors` to `true`, so analyzer findings fail every build instead of only builds that pass the flag. Existing solutions keep their own file. The guides and their skill copies now describe the new default.
- build: Treat warnings as errors by default in this repository
  > The root 'Directory.Build.props' now sets `TreatWarningsAsErrors` to `true`, so contributor commands no longer pass the flag.
- docs(testing): Document test-kit distribution decision
  > Record the dependency-profile trade-off for shared testing kits and update the testing convention, package catalog and adoption guidance. Synchronize the bundled convention and decision references; provider-specific kits remain opt-in while Testing.Core groups lightweight Core resources.
- feat(Automation): Add managed line endings to boilerplate
  > Ship a .gitattributes file in the boilerplate so generated and existing text files use LF consistently across platforms.

### 8.3.0

- feat(Automation): Embed dotnet-outdated and add boilerplate synchronization
  > `DependencyUpgrader` finds and upgrades outdated packages with `DotNetOutdatedTool.Core`, the library behind [dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated), so no global tool is needed; central transitive pins are still upgraded in `Directory.Packages.props`. Every NuGet client library is pinned to 8.0.0 to stay aligned with `NuGet.Packaging`.
  >
  > `BoilerplateSync` brings an existing solution's boilerplate up to date by rewriting only the content between the anarchy-toolkit markers and creating missing packaged files, exposed through the new `make boilerplate_sync` target. `FileHelper.ExistingEntryPath` no longer fails when the directory is missing, which broke boilerplate comparisons for solutions lacking a packaged folder.
- feat(Automation.Build): Upgrade dependencies without the global tool and sync boilerplate
  > `UpgradeDependencies` now runs on the embedded dotnet-outdated library through `DependencyUpgrader` instead of installing and invoking the global `dotnet-outdated-tool`; `--dependency-install-tool` (`INSTALL_TOOL`) is obsolete and ignored with a warning. The tests faking the global tool are replaced by unit tests of the upgrader.
  >
  > The new `SyncBoilerplate` target lets a solution adopt the newest packaged boilerplate after the initial bootstrap, rewriting the anarchy-toolkit blocks and adding missing files, with a dry-run mode.
- chore(release): Bump Automation, Automation.Build and Automation.Build.Cli to 8.3.0

### 8.2.1

- build(deps): Upgrade AWS SDK, Docfx, identity, Serilog and Sonar dependencies
  > Patch and minor upgrades of AWSSDK.*, Docfx.App, Microsoft.Identity.Client, the IdentityModel token packages, Serilog, Serilog.Sinks.Console and SonarAnalyzer.CSharp (embedded by Automation for bootstrapped solutions). Packages referencing them and their dependents get a patch release.

### 8.2.0

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- feat(Automation): Bootstrap solutions with the Sonar analyzers
  > 'SolutionBootstrapper' now pins 'SonarAnalyzer.CSharp' in 'Directory.Packages.props' at the toolkit's own version
  > (embedded at build time), references it from 'Directory.Build.props' with the packaged 'SonarLint.xml', keeps it out of
  > compiler builds the same way this repository does, and lists 'SonarLint.xml' among the solution items. Existing
  > solutions are not touched.
  >
  > The Sonar rule severities move into the packaged '.editorconfig' managed block (with the switch-section braces comment
  > it was missing), so bootstrapped solutions lint like this repository and '--append-existing' keeps syncing them.
- chore(release): Bump the reformatted packages and Automation

### 8.1.0

- perf(Automation): Create and edit solutions in process
  > Bootstrap and scaffolding write solutions with Microsoft.VisualStudio.SolutionPersistence, following the dotnet sln add folder rules, instead of starting a dotnet process per change.
- perf(Automation.Build): Start the test environment in the background
  > StartTestEnvironment pulls and starts Compose before restore and layering checks; WaitForTestEnvironment joins it after Lint and TestUnit. End-to-end tests run after integration tests; TestIntegrationAndEndToEnd is an opt-in target that runs both in parallel.
- feat(Automation): Accept release exemptions when validating versions
  > 'ReleaseVersionTasks' gains a Validate overload taking reviewed exemptions: an exempt project that is new or still
  > at its baseline version no longer forces its dependents' bump check, and an exemption naming any other project fails.
  > make validate_release forwards RELEASE_EXEMPT, so a branch planned with exemptions validates with the same list.
- feat(Automation.Build): Pass release exemptions to ValidateLocalRelease
  > ValidateLocalRelease parses --ReleaseExempt like GeneratePlannedRelease, so release validation agrees with a release
  > plan that kept reviewed initial-version packages unchanged. The guide and contribution rules now pass the same list.
- fix(Automation): Skip Git-ignored make target files when discovering skill commands
  > Ignored local .mk files made skills_validate fail locally while CI passed. Discovery now asks Git once for ignored
  > files and leaves them out; untracked files that are not ignored still count, and outside a Git repository discovery
  > is unchanged.
- docs(Automation): Recommend build.anarchy.ps1 for Windows CI and clarify adoption of the build project
- feat(Automation): Exclude the build host from solution builds of new solutions
  > 'SolutionFiles' can add a project without building it, and new solutions add build/_build.csproj that way, with a
  > build/README.md explaining that the build host only runs the build and is never packed or deployed. New solutions no
  > longer compile the build host in solution builds; existing solutions and scaffolding into them are unchanged.
- feat(Automation.Build): Format the excluded build host and write its README during setup
  > Lint and LintFix format build/_build.csproj on its own, since solution workspaces skip projects the solution does not
  > build. SetupBoilerplate writes build/README.md when it is missing.
- feat(Automation): Add the Cli application kind
  > ApplicationKind.Cli generates an Apps/Cli/<Name> executable on Runtime.Cli: an entry point calling
  > CliEntryPoint.RunAsync, a startup registering a sample hello command, and a README. Container, Lambda and Swagger
  > options are rejected with UnsupportedCliApplicationOptionException, and no web dependency-injection test is generated.
  >
  > src/Apps/Cli joins the default folder-mode application folders; solutions that saved an explicit applicationFolders
  > list add it to scaffold CLI apps. Presets do not apply to CLI apps, which have no ModuleLibBootstrap line.
- docs(Automation.Build): List src/Apps/Cli in the layering preferences example
- feat(Automation): Add a root AGENTS.md and README map when installing agent skills
  > 'SolutionGuideFiles' writes AGENTS.md, explaining the toolkit's role in the solution to coding agents, and a README.md
  > mapping the project READMEs, each only when the solution has none. Bootstrap with skills writes them once the projects
  > exist; scaffolding applications refreshes only the README's marked map and never touches a README without it.
- feat(Automation.Build): Add the root AGENTS.md and README map when SetupBoilerplate installs skills

### 8.0.0

- feat(Automation)!: Scaffold test suites, single-app prefix layouts and multi-trigger Lambda APIs
  > - `anarchy-toolkit scaffold tests <kind> --for <project>` adds a source project reference and its mirrored test folder; generated web applications get dependency-injection tests.
  > - Prefix single-app bootstraps generate one `Apps.<name>` project without a separate Runtime library; `tests/Common` references it, or the outermost library.
  > - API Lambda handlers serve REST API, HTTP API v2 and Application Load Balancer triggers; entry points add the Systems Manager Parameter Store once when they reference `Bootstrap.Aws`.
  > - Worker correlation options, shared auth settings for web applications only, and release notes that render commit bodies as blockquotes.
  >
  > BREAKING CHANGE: generated Lambda handler names and the container Parameter Store configuration differ from earlier scaffolds.
- feat(Automation): Reference later single-app scaffolds from the Common test project
- feat(Automation.Build): Apply baseline-relative mixed-severity release plans
  > `make release_bump RELEASE_PLAN='A=major,B=minor' RELEASE_BASE=<ref>` gives each dependent the strongest bump reaching it, keeps sufficient earlier bumps and rejects insufficient ones before writing.

### 7.0.0

- **Breaking:** follows `Automation` (single-app layout and make target files).

### 6.0.0

- Ship the boilerplate with managed blocks in the Makefile, make targets, scripts and `nuget.config`.
- Add `IPackageHierarchyBuild` (`CheckPackageHierarchy`), moved from the toolkit's own build: within a layer, a package references only its name ancestors or the `AllowedPackageReferences` pairs.
- Update dependencies for the current package release.

### 5.0.0

- Expose engine-neutral extension namespaces, retaining obsolete Fallout-namespace forwarding extensions.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Automation)!: Improve scaffolds build helpers and skills

### 4.0.1

- Update Automation's generated build configuration, documentation settings and build-host namespaces.
- Update Automation to fix bootstrapped build hosts.

### 4.0.0

- **Breaking:** the layering check defaults follow the new `Apps` layer and folders (from `Anarchy.Toolkit.Automation` 4.0.0).
- The layering check ignores `ProjectReference`s with `ReferenceOutputAssembly="false"`, which only order the build.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.

### 3.0.0

- Update the Automation dependency for its breaking application-scaffold defaults and explicit entry points.

### 2.0.1

- Add opt-in Compose readiness for integration and end-to-end tests, plus one-shot Flyway migrate/info targets for adopters.
- Updated the Automation dependency for its bundled telemetry guidance.

### 2.0.0

- Breaking: Generate release entries in each package's `RELEASE-NOTES.md` instead of its README.
- fix(Automation.Build): Handle Windows directory containment
- chore(build): Format package release notes property

### 1.0.0

- Breaking: use descriptive `ConfigurationValueSet`, `EnvironmentValueSet`, and `RuntimeValueSet` types without namespace-clash aliases; public automation default changes are classified as breaking. This newly named package remains at its initial 1.0.0.
- Add `AnarchyBuild` as the standard build host, with Fallout as the underlying engine.
- New package identity, renamed from `Anarchy.Toolkit.Build.Fallout`; versions below are historical releases under that package ID.
- Breaking: replace the ECR-named container targets with registry-neutral `Container*` targets, move the Dockerfile default to `docker/Dockerfile` and the publish output to `artifacts/Container/<app>`. The package remains at its initial 1.0.0 on this branch.
- Add optional unified automation preferences and build preference show/set/unset/configure targets, preserving existing Fallout parameter precedence.
- Added `IBuildTelemetry` and `[BuildTelemetry]`, which add consumer sinks alongside Fallout's logging and expose the
  toolkit telemetry to build code.
- Establish adopter organization conventions and apply application-folder mappings only when folder-based layering is selected.
- `CheckLayering` and `GenerateDependencyMap` resolve optional `layering` overrides from `.anarchy-toolkit.json` against the folder-mode baseline; a missing file or mode is valid.

### Historical releases under `Anarchy.Toolkit.Build.Fallout`

### 3.10.0

- feat(Build.Cli): ship the conventions and onboarding guides in the agent skills

### 3.9.0

- fix(Build.Cli): pack the boilerplate at its source paths
- feat(Build.Cli): ship a generic .gitignore synced through a managed block
- feat(Build.Cli): show, diff and dry-run the boilerplate before installing it
- feat(Build.Cli): keep the packaged .editorconfig in a managed block
- feat(Build.Fallout): make the source and test roots configurable
- feat(Build.Fallout): accept test kind aliases and run unit tests before delivery
- docs(mock-server): add a guide covering recording and migrating from MockServer
- feat(Build.Cli): ship adoption and runtime composition skills

### 3.8.0

- feat(Build.Cli): add opt-in agent skills to the boilerplate
- feat(Build.Fallout): validate and sync agent skills
- fix(Build.Cli): print a plain title on narrow terminals
- fix(Build.Cli): keep shell completion working for including Makefiles

### 3.7.0

- feat(Build.Fallout): run the mock server with or without its UI

### 3.6.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata
- fix(mock-server): default to port 6001, which browsers allow

### 3.6.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1
- feat(Build.Cli): scaffold APIs without the Swagger theme and UIs with the logo and theme toggle

### 3.5.0

- feat: `MockServerSyncOpenApi` target (`MockServerOpenApi`, `MockServerOpenApiOutput`, `MockServerOpenApiDryRun`) adding expectations for new OpenAPI endpoints

### 3.4.0

- feat: `IMockServerBuild`, running a mock server host in the foreground, in the background or around integration and end-to-end tests

### 3.3.1

- docs: expand XML docblocks across all projects for the DocFX API reference

### 3.3.0

- feat(Build.Fallout): add IApiReferenceBuild generating a DocFX API reference from the compiled assemblies

### 3.2.0

- Target output is formatted with Spectre.Console: `ListProjects`, `ListPackages` and the `RunApp`/`RunApps` app hints print tables, `GenerateAppSettings` prompts per file with masked input for secrets, the release targets end with a summary of version changes (changed or dependent), and `Publish` numbers each push and prints a summary.
- The dependency upgrade lists outdated packages within its version lock (`--highest-minor` for `Major`, `--highest-patch` for `Minor`), and prints each step under its own heading.
- `System.Security.Cryptography.Xml` aligned with the .NET 10 LTS (10.0.15, down from 11.0.0).

### 3.1.0

- `IDockerBuild` gains the overridable `DockerReadinessCheck`, a custom check `DockerWaitRunning` polls once the container is running, for containers without a health check.

### 3.0.0

- feat(Build.Fallout): replace AWS release flows with Docker and container builds

### 2.0.0

- **Breaking:** layering, dependency map, release version and notes, Git hook, lint staging and local process tasks, their entities and the connection-string helpers moved to `Anarchy.Toolkit.Build.Cli` (namespaces `Anarchy.Toolkit.Build.Cli.Core.*` and `.Infrastructure.Helper`). Targets are unchanged; update `using` directives that referenced them directly.
- `ILayeringBuild` gains the `LayeringLayers` and `LayeringApplicationFolders` parameters, so layers and application folders (e.g. `src/Api=Web`) can be configured in `.fallout/parameters.json`.
- The packaged Makefile and scripts now come from `Anarchy.Toolkit.Build.Cli`.

### 1.0.2

- chore(deps): update AWS SDK packages
