## Releases

### 9.2.0

- feat(Automation): Generate test projects that run their tests
  > Bootstrapped test projects got their test packages only through the common project, so the build did not detect them and the first tests added never ran, with a green target. Each one now references `xunit.v3` itself, with `<OutputType>Exe</OutputType>`, and an `AllowNoTests` target that lets the test targets succeed while it is empty; remove that target once the project has tests.
  >
  > Existing solutions are not changed: in each test project they already have, set `<OutputType>Exe</OutputType>` and add `<PackageReference Include="xunit.v3" />`, with its version in `Directory.Packages.props`.
- docs(Automation): Explain what makes a project run as a test project
  > The testing convention, ADRs 0008 and 0013 and the build and pitfalls guides state that a test project declares its own runner, and what ignoring exit code 8 also lets through. The `anarchy-develop` skill tells agents to declare the runner and to check that the first test of a project ran.

### 9.1.0

- feat(Automation): Generate an opt-in response-streaming Lambda entry point
  > `ApplicationSpec.ResponseStreaming` adds `EntryPointLambdaStreaming`, a subclass of the generated `EntryPointLambda`, so preset hooks and configuration sources are inherited instead of copied. It requires `ApiLambda`; without the option the generated files are unchanged.

### 9.0.1

- Validate predictable preset copy failures before bootstrap writes files. Keep preset file and skill paths within their intended roots and diagnose circular links.
- Install newly selected Make targets and their includes in one upgrade. Preserve existing custom files and add new central package pins outside conditional groups.
- Forward Make values literally, keep `COMPILE=true` and the existing unknown-target behavior, and use a read-only profile lookup in the launcher. Explicit Compose identity is carried through test and migration wrappers.
- Append generated mock expectations without rewriting JSON comments. Stop scheduling dependency lookups after cancellation.

### 9.0.0

- **Breaking:** bootstrap and boilerplate synchronization no longer create `banner-compact.sh` and `banner-wide.sh` when the solution preserves or replaces `scripts/console/banner.sh`. If your own banner calls them, copy both from the packaged boilerplate (`anarchy-toolkit boilerplate show <path>`).
- **Breaking:** the `INSTALL_TOOL` variable of `make upgrade_dependencies` and the `--dependency-install-tool` parameter (`DependencyInstallTool`), already ignored, are removed. Drop them from scripts and pipelines, and run `make boilerplate_sync` to update the make target.
- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- feat(Automation): Refresh the README map on demand, leave out unused companions and accept blank exemptions
  > `SolutionGuideFiles.SyncReadmeMap` tells apart an updated, unchanged, missing or unmarked README and supports a dry run. Synchronization and bootstrap no longer create the banner variants when the solution keeps its own `banner.sh`, the only file using them.
  >
  > A blank RELEASE_EXEMPT, as CI variables often are, means no exemptions instead of failing; malformed lists still fail.
- docs: Describe the new telemetry, snapshot, web and boilerplate behaviour
  > Also records that NuGet advisories stay warnings under make compile, verified on a bootstrapped solution.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- docs(Bootstrap): Use ModuleLibBootstrap instead of its obsolete name
  > The guides, package documentation and agent skills still recommended `ModuleLibConfiguration`, which only remains for compatibility.

### 8.8.0

- docs: Document the toolkit's limits, preset overrides, advisories and shared mocks
  > State that deployment, infrastructure as code and deployed-environment tests are outside the toolkit, explain how presets use boilerplate overwrite and preserve, finish the NuGet advisory guidance for existing solutions and presets, and add a guide section on sharing mocks across solutions. The skills and their synced references carry the same guidance.
- refactor(Automation): Remove the make nuke compatibility alias
  > make anarchy is the only entry point to the build project. The alias, its help text, the end-to-end assertions and the documentation and skill references to it are removed, and the build launcher no longer prints blank lines around its environment messages.
- docs(Automation): Drop the build engine branding from generated text and skills
  > The dependency map page, the build host README template, the package README and the distributed skills no longer say the build is powered by a specific engine. The anarchy-adopt skill explains that Anarchy builds are fully compatible with Fallout and mostly with NUKE targets.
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
- fix(Automation): Size the boilerplate banner and title from the terminal's columns
  > banner.sh and title.sh read the width with stty size on /dev/tty, so they follow the
  > real terminal even when stdout is piped, fall back to 40 columns without a terminal and
  > stay silent when there is none. Narrow terminals get the red title bar.

### 8.5.0

- feat(Automation): Lint-clean generated code, implied-interface pruning, symlink-safe presets and managed boilerplate blocks
  > Generated C# now sorts its leading using block at render time and fixes brace placement, so a scaffolded solution passes 'dotnet format --verify-no-changes' for any root namespace. The generated 'Build.cs' drops interfaces another listed interface implies, using a map checked against Automation.Build by reflection. Library names may be dotted ('NameRules.IsValidLibraryName'), keeping every name valid today.
  >
  > A shared 'PhysicalPath' resolver replaces four private symlink resolvers, and saved preset references are computed and loaded against the physical solution root. Every non-skill boilerplate file now carries a managed block, so upgrades merge the block instead of replacing the file.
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
  > `BoilerplateSync` brings an existing solution's boilerplate up to date by rewriting only the content between the anarchy-toolkit markers and creating missing packaged files, exposed through the new `make boilerplate_sync` target. `FileHelper.ExistingEntryPath` no longer fails when the directory is missing, which broke boilerplate comparisons for solutions lacking a packaged folder. The new `boilerplate.preserve` preference lists solution-relative files or folders the sync never rewrites or creates.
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
- fix(Automation): Skip Git-ignored make target files when discovering skill commands
  > Ignored local .mk files made skills_validate fail locally while CI passed. Discovery now asks Git once for ignored
  > files and leaves them out; untracked files that are not ignored still count, and outside a Git repository discovery
  > is unchanged.
- docs(Automation): Recommend build.anarchy.ps1 for Windows CI and clarify adoption of the build project
- feat(Automation): Exclude the build host from solution builds of new solutions
  > 'SolutionFiles' can add a project without building it, and new solutions add build/_build.csproj that way, with a
  > build/README.md explaining that the build host only runs the build and is never packed or deployed. New solutions no
  > longer compile the build host in solution builds; existing solutions and scaffolding into them are unchanged.
- feat(Automation): Add the Cli application kind
  > ApplicationKind.Cli generates an Apps/Cli/<Name> executable on Runtime.Cli: an entry point calling
  > CliEntryPoint.RunAsync, a startup registering a sample hello command, and a README. Container, Lambda and Swagger
  > options are rejected with UnsupportedCliApplicationOptionException, and no web dependency-injection test is generated.
  >
  > src/Apps/Cli joins the default folder-mode application folders; solutions that saved an explicit applicationFolders
  > list add it to scaffold CLI apps. Presets do not apply to CLI apps, which have no ModuleLibBootstrap line.
- feat(Automation): Add a root AGENTS.md and README map when installing agent skills
  > 'SolutionGuideFiles' writes AGENTS.md, explaining the toolkit's role in the solution to coding agents, and a README.md
  > mapping the project READMEs, each only when the solution has none. Bootstrap with skills writes them once the projects
  > exist; scaffolding applications refreshes only the README's marked map and never touches a README without it.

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

- **Breaking:** a single-app solution's layers are `Core < Infrastructure < Bootstrap < Runtime`: the application is the only Runtime project, named after its type (`WebApi`, `WebUi`, `Worker`), and its settings and a UI's fake auth service live in the Infrastructure and Bootstrap libraries. `App` is refused as an application name (macOS will not run an executable ending in `.App`).
- **Breaking:** the make targets are `solution.mk` (formerly `application.mk`) and `application.mk`: the packaged one runs a monorepo's applications (`PROJECT_NAME`, `PROJECT_PATH`, `PROJECT_NAMES`, formerly `APP_NAME`, `PROJECT`, `APP_NAMES`), while a single-app solution gets one generated for its application, which it owns. `apps.mk` and `apps-monorepo.mk` are gone; `MakeTargetFiles.Application` replaces `Apps` and `AppsMonorepo`. Upgrading: run `make boilerplate`, then replace `apps.mk` with `application.mk`.
- **Breaking (generated output):** templates use `ModuleLibBootstrap` and `WebAppEntryPoint.Run`, and UIs serve their pages at the site root: scaffolding into an existing solution needs `Bootstrap` 2.2.0, `Runtime.Web` 3.1.0 and `Runtime.Web.Ui` 4.0.0 pinned in `Directory.Packages.props`.
- Scaffold from templates embedded from `Templates/*.tpl` (`TemplateFiles`) instead of inline strings; generated projects inherit the build properties of `Directory.Build.props`, group their references with comments, and every library and test project gets a `README.md` on its place in the architecture.
- Fix local ports of later scaffolds ignoring `WebAppEntryPoint.Run` calls, and keep `Directory.Packages.props` sorted when adding versions.

### 6.0.0

- **Breaking:** scaffolded jobs register the heartbeat (`workers.heartbeat`, default `true`), and bootstrap no longer saves `scaffolding.appSettings` unless asked; scaffolds detect shared settings from `Directory.Build.props`.
- Add root namespaces (`scaffolding.rootNamespace`, `scaffolding.namespacePrefix`), presets (`anarchy-preset.json`), `aws.parameterStorePaths`, `workers.*` and container jobs.
- Sync the managed block of the Makefile, make targets, top-level scripts and `nuget.config`, not only of `.gitignore` and `.editorconfig`.
- **Breaking (generated output):** APIs, UIs and worker jobs get a single `EntryPoint`: the local host, or with `Container` the container host when `RUNTIME_HOST` is `container`. UIs sign in locally against a fake auth service (`Runtime/FakeAuth`); real authentication is the developer's to implement. The bootstrapped `Build` class is `internal`.
- **Breaking:** a single-app solution's application is the final layer's only project, named after its folder (`src/App/App.csproj`), instead of a project inside that folder.
- Add the `packages` layout (`SolutionLayoutPreset.Packages`, the `layering.packages` preference): a package monorepo like the toolkit, with one versioned package per layer, `RELEASE-NOTES.md` files and the package hierarchy check.
- Add `PackageHierarchyTasks` and `AllowedPackageReference`, moved from the toolkit's own build.
- Split the make targets (`apps.mk`, `apps-monorepo.mk`, `packages.mk`) and install only the ones relevant to a solution: application, container and mock server targets arrive with what needs them, packaging targets only in a package monorepo (`MakeTargetFiles`).

### 5.0.0

- **Breaking:** `make run_app` now runs the project supplied via `PROJECT`; use `make anarchy_run_app APP_NAME=...` for the build-host workflow.
- **Breaking (generated output):** UIs are scaffolded with a single `EntryPoint` (and `StartupObject`), either the local web host or, with `Container`, the container web host, instead of `EntryPointLocal` plus `EntryPointContainer` and a `RUNTIME_HOST` dispatch. API and job output is unchanged; existing UIs are not modified.
- The dependency map follows the light/dark mode of the page embedding it (read from the parent page, or posted as an `anarchy-theme` message) and hides its own switch there; opened directly it keeps the switch.
- feat(Automation)!: Improve scaffolds build helpers and skills

### 4.0.1

- Generate shared build configuration, code-analysis and documentation settings in new solutions, and derive the build-host namespace from the solution name. Existing solutions are unchanged.
- Fix bootstrapped build hosts by importing the Fallout extension methods, removing an unused import and declaring a namespace.
- Make the boilerplate `.gitignore` ignore only the solution-root `packages/` folder, so source folders named `Packages` are tracked again.

### 4.0.0

- **Breaking:** the default layers become `Core < Infrastructure < Bootstrap < Runtime < Apps`: applications go to `src/Apps/{Apis,Jobs,Ui}` (or `src/Apps.<Kind>.<Name>`), libraries to `src/Library/<Layer>` (or `src/Library.<Layer>`), and no Automation library is created.
- Bootstrapped solutions get `build/Build.cs`, Unit, Integration, EndToEnd and Common test projects, an optional mock server, shared AppSettings in monorepos (`scaffolding.appSettings`), solution-name namespaces and a `solution items` folder, without a samples folder.
- Scaffolded APIs include Swagger unless left out (`--no-swagger`, `scaffolding.swagger`), and only Lambda entry points reference the AWS packages.
- The boilerplate adds `scripts/build.anarchy.ps1`, a PowerShell launcher for Windows.
- The dependency map follows the Anarchy design tokens with a light/dark switch and draws graphs with the ELK layout.
- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.

### 3.0.0

- Breaking: scaffold jobs as runnable workers by default, rather than Lambda-only libraries; choose a one-shot job explicitly when needed.
- Generate explicit local entry points, optional container and Lambda handlers, and application-specific startup names in folder layouts.

### 2.0.1

- Add Make targets to prepare local test containers and provision adopter-owned Flyway migrations.
- Updated the bundled telemetry decision to describe the optional DogStatsD adapter.
- Updated bundled conventions, decisions, and adoption guidance for CloudEvents, Kafka, and event persistence.

### 2.0.0

- Breaking: Generate release entries in each package's `RELEASE-NOTES.md` instead of its README.
- chore(build): Format package release notes property

### 1.0.0

- New package identity, renamed from `Anarchy.Toolkit.Build.Cli`; versions below are historical releases under that package ID.
- Breaking: rename the public build-package version constant to `ToolkitPackageVersions.AutomationBuild`, the engine-file helper to `BuildEngineParameters`, and the `BuildHostScaffolder.Create` version parameter to `automationBuildVersion`; public automation default changes are also classified as breaking. This newly named package remains at its initial 1.0.0.
- Expose `make anarchy` and `make anarchy_help` as the canonical build commands, with `fallout` and `nuke` compatibility aliases, and rename the launcher to `scripts/build.anarchy.sh`.
- Add optional root-level automation overrides in `.anarchy-toolkit.json`, with shared validated read/edit operations and no required configuration file.
- Establish adopter organization conventions and ship guidance for selecting folder-based or prefix-based layering.
- Keep application-folder mappings out of prefix-based layering checks.
- Resolve optional layering overrides against the in-code folder baseline; a missing file or mode is valid and does not trigger layout inference. The unified schema covers all persistable automation preferences.
- Scaffold APIs and jobs with provider-neutral application telemetry.
- Add named `monorepo` and `single-app` layout presets, including one custom application-folder mapping, without changing the in-code monorepo baseline.
- Show the source of each effective saved/default preference and accept invocation-supplied values from the Fallout build target.

### Historical releases under `Anarchy.Toolkit.Build.Cli`

### 1.9.0

- feat(Build.Cli): ship the conventions and onboarding guides in the agent skills

### 1.8.0

- fix(Build.Cli): pack the boilerplate at its source paths
- feat(Build.Cli): ship a generic .gitignore synced through a managed block
- feat(Build.Cli): show, diff and dry-run the boilerplate before installing it
- feat(Build.Cli): keep the packaged .editorconfig in a managed block
- docs(mock-server): add a guide covering recording and migrating from MockServer
- feat(Build.Cli): ship adoption and runtime composition skills

### 1.7.0

- feat(Build.Cli): add opt-in agent skills to the boilerplate
- fix(Build.Cli): print a plain title on narrow terminals
- fix(Build.Cli): keep shell completion working for including Makefiles

### 1.6.0

- feat(Build.Fallout): run the mock server with or without its UI

### 1.5.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata
- fix(mock-server): default to port 6001, which browsers allow

### 1.5.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1
- feat(Build.Cli): scaffold APIs without the Swagger theme and UIs with the logo and theme toggle

### 1.4.0

- feat: `OpenApiExpectationSync` adds mock server expectations for OpenAPI/Swagger endpoints (file or URL, JSON or YAML) that have none, never changing existing ones and reporting changed or removed endpoints; `mock_server_sync_openapi` Make target

### 1.3.0

- refactor: `LocalPorts` moved to `Anarchy.Toolkit.Core.Helper` (now references Anarchy.Toolkit.Core)
- feat: `mock-server.mk` boilerplate targets for `IMockServerBuild`

### 1.2.2

- docs: expand XML docblocks across all projects for the DocFX API reference

### 1.2.1

- `install-sdk.sh` installs the pinned feature band (e.g. `10.0.1xx`) when `global.json` only lets patches roll forward, the default, instead of a newer feature band its own check rejects; it also announces what it installs before downloading.
- `build.anarchy.sh` ignores a `DOTNET_EXE` that is not an executable (e.g. left over from a removed Homebrew SDK) and uses `dotnet` from `PATH`.
- The bootstrap scripts print standard headings and colors through `title.sh`, `subtitle.sh` and `colors.env`; `install-sdk.sh` shows a title when run on its own and a subtitle when part of `install_dev_env`.

### 1.2.0

- Configurable console banners: `IConsoleBanner`, `AnarchyConsoleBanner` and `ConsoleBannerOptions` let tools keep Anarchy's banner, render their own or print none.
- `LocalContainerTasks.WaitForRunning` gains an overload with a readiness callback.

### 1.1.0

- feat(Build.Fallout): replace AWS release flows with Docker and container builds

### 1.0.0

- Introduced solution bootstrapping and scaffolding with configurable layering, application templates and the build operations extracted from Build.Fallout.
