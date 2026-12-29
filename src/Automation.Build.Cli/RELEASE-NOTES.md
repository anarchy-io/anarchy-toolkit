## Releases

### 9.2.0

- feat(Infrastructure.Http): Add an opt-in outgoing header handler
  > `AddOutgoingHeader` forwards an ambient value on the clients that register it, for hosts without an `HttpContext`. The value is read on every send; null, blank and control-character values are skipped, a header the request already has is kept, and an added header is removed after the send so a retry reads the value again.
- feat(Automation): Generate an opt-in response-streaming Lambda entry point
  > `ApplicationSpec.ResponseStreaming` adds `EntryPointLambdaStreaming`, a subclass of the generated `EntryPointLambda`, so preset hooks and configuration sources are inherited instead of copied. It requires `ApiLambda`; without the option the generated files are unchanged.
- feat(Automation.Build.Cli): Add the response-streaming scaffold option
  > `scaffold api` accepts `--response-streaming` together with `--lambda-api`, in either order, and the wizards offer it after the API Gateway Lambda question, defaulting to No.
- docs(Runtime.Web.Aws): Describe the scaffolded streaming entry point
  > Streaming applies to the whole function, so the buffered and streaming classes deploy as separate functions from one assembly. Existing applications get the same result by removing `sealed` and adding the subclass.
- chore(release): Bump the dependents of Infrastructure.Http
  > Minor bumps for the packages that depend on `Infrastructure.Http`, directly or through `Runtime.Web`, which gains the outgoing header handler.

### 9.1.0

- Generate folder-mode libraries without adding their files or `obj` output to the parent layer’s implicit SDK items. Report custom parents that need manual exclusions.
- Embed updated package pins, including Automation.Build 9.1.0. The mock-server runtime is not loaded by the CLI; newly generated build hosts use the updated lifecycle behavior.
- Includes preset validation, one-run boilerplate synchronization and the updated runtime and test kit dependencies. See Automation.Build’s stop-before-upgrade instructions for running servers with PID-only state.

### 9.0.0

- **Breaking:** bootstrap and boilerplate synchronization no longer create `banner-compact.sh` and `banner-wide.sh` when the solution preserves or replaces `scripts/console/banner.sh`. If your own banner calls them, copy both from the packaged boilerplate (`anarchy-toolkit boilerplate show <path>`).
- **Breaking:** the `INSTALL_TOOL` variable of `make upgrade_dependencies` and the `--dependency-install-tool` parameter (`DependencyInstallTool`), already ignored, are removed. Drop them from scripts and pipelines, and run `make boilerplate_sync` to update the make target.
- chore(deps): Upgrade the AWS SDK, IdentityModel and MySqlConnector dependencies
  > Moves AWSSDK.Core, KeyManagementService, SQS, SecretsManager and SimpleNotificationService to their latest 4.1.10x builds, the IdentityModel token packages to 8.26.0 and MySqlConnector to 3.1.0.
- feat(Core): Add the process snapshot participant contract
  > `IProcessSnapshotParticipant` lets application code and toolkit packages act before a process snapshot and after a restore, as AWS Lambda SnapStart does. Its order runs warm-up before resources are released, and renews resources first after a restore; `AddProcessSnapshotParticipant` registers participants.
- feat(Testing): Add a throwing metric recorder and series lookup, and skip uninvocable fixture constructors
  > `ThrowingMetricRecorder` proves that a failing metric sink does not break business flow, and `InMemoryMetricRecorder.Series` finds the records carrying a set of tags.
  >
  > `EntityFixtureBase` skips constructors with ref struct or pointer parameters, which reflection cannot invoke, and names the constructor that failed.
- fix(Core.Telemetry): Keep metric failures out of the business flow
  > A metric recorder that throws is logged once per call and never rethrown, so metrics recorded in finally blocks can neither skip clean-up nor replace the exception in flight. Adds the metric suffixes for JIT time, query time, retries and pool use.
- feat(Runtime): Run process snapshot participants in order
  > `RunBeforeSnapshotAsync` and `RunAfterRestoreAsync` are the building blocks for hosts that support snapshots; a failing participant is logged and does not stop the others.
- fix(Runtime.Web): Keep collection items out of validation logs
  > `ModelStateValidationException` prints every collection as its number of items, so list contents no longer reach the logs. It also no longer throws when the invalid model is itself a list or a string, which turned a bad request into a server error.
- feat(Runtime.Web): Measure failed and cold requests, and log route patterns
  > Requests that throw are now measured, tagged 500 unless the response had started; request methods are bounded; and the first request to each action is tagged `cold_start` and records `jit_time`.
  >
  > The finish log carries the matched route pattern instead of the requested path, which can hold identifiers or secrets: its property is now `Route` instead of `Path`, so update log queries that use it.
- feat(Runtime.Aws): Add an SQS entry point with partial batch failure and SnapStart hooks
  > `SqsLambdaJobEntryPointBase` handles each message in its correlation scope and reports only the failed ones; `NonRetryableMessageException` acknowledges a message that can never succeed. The event source mapping must enable ReportBatchItemFailures. FIFO order is not preserved after a failure unless the batch size is 1.
  >
  > `LambdaJobEntryPointBase` registers the SnapStart hooks that run the process snapshot participants. The package now references Infrastructure.Messaging.Aws.
- feat(Runtime.Web.Aws): Run process snapshot participants with Lambda SnapStart
  > Both entry points register the hooks once. The multi-trigger one builds the host of the deployed handler before the snapshot, because it otherwise builds hosts on the first request, after a restore.
- feat(Automation): Refresh the README map on demand, leave out unused companions and accept blank exemptions
  > `SolutionGuideFiles.SyncReadmeMap` tells apart an updated, unchanged, missing or unmarked README and supports a dry run. Synchronization and bootstrap no longer create the banner variants when the solution keeps its own `banner.sh`, the only file using them.
  >
  > A blank RELEASE_EXEMPT, as CI variables often are, means no exemptions instead of failing; malformed lists still fail.
- feat(Automation.Build): Add the SyncReadmeMap target and accept blank release exemptions
  > `make readme_map_sync` regenerates the project map of the root README for projects added by hand, with DRY_RUN=true to preview it. `GenerateLocalRelease` treats a blank exemption as none.
- feat(Automation.Build.Cli): Explain the boilerplate files an upgrade leaves out
- docs: Describe the new telemetry, snapshot, web and boilerplate behaviour
  > Also records that NuGet advisories stay warnings under make compile, verified on a bootstrapped solution.
- fix(Core): Register process snapshot participants so each resolves on its own
  > The container resolves a list of services all or nothing, so one participant that could not be created hid every other. `AddProcessSnapshotParticipant` now records a registration that resolves only its participant.
- fix(Runtime): Run the remaining snapshot participants when one cannot be created or ordered
  > A constructor, factory or `Order` getter that threw skipped every participant, including the clean-up of the database pools before a snapshot and after a restore. Only the failing participant is now logged and skipped.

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
- docs(Automation.Build.Cli): Remove the build engine from the bootstrap description
- chore(release): Bump the packages affected by the dependency upgrades and the toolkit changes
  > Automation is a minor bump for the removed make nuke alias and the updated generated text and skills, with its dependents; Infrastructure.Http.Msal and the AWS packages are patch bumps for the upgraded MSAL and AWS SDK dependencies.

### 8.7.0

- chore(NuGet): Update dependencies and move shared package metadata to the root props
  > Upgrades the AWS SDK, Systems Manager configuration and OpenTelemetry exporter versions, and folds the metadata of src/Directory.Build.props into the root Directory.Build.props.
- feat(Automation): Let presets overwrite and preserve boilerplate files
  > A preset boilerplate entry can set 'overwrite' to replace a packaged file such as 'scripts/console/banner.sh', and boilerplate synchronization then leaves it alone by reading the saved presets. A preset can also list 'preserve' paths, which bootstrap adds to 'boilerplate.preserve' when not already listed.
- docs(Automation): Explain the namespace prefix and root namespace in the agent skills
- docs(Automation.Build.Cli): Explain the namespace prefix and root namespace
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
- feat(Automation.Build.Cli): Add --version, dotted library names and symlink-safe preset references
  > 'anarchy-toolkit --version' prints the tool version and the help title shows it. 'scaffold library' accepts dotted names such as 'Telemetry.MonitoringEvents', and bootstrap stores preset folders relative to the symlink-resolved solution root.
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
- feat(Testing): Add reusable host and HTTP test fakes
  > Add configurable host-environment creation, a host-lifetime fake, and a delegate HTTP handler to the existing base kit without adding provider SDK dependencies. Move the generic TestCaseBase<TAppSettings> declaration into its own file and migrate matching worker, environment and HTTP handler setups.
- docs(testing): Document test-kit distribution decision
  > Record the dependency-profile trade-off for shared testing kits and update the testing convention, package catalog and adoption guidance. Synchronize the bundled convention and decision references; provider-specific kits remain opt-in while Testing.Core groups lightweight Core resources.
- feat(Automation): Add managed line endings to boilerplate
  > Ship a .gitattributes file in the boilerplate so generated and existing text files use LF consistently across platforms.
- chore(Testing.Runtime.Web): Remove unused hosting import

### 8.3.1

- build(deps): Upgrade Dapper and xUnit
  > Upgrades Dapper to 2.1.100, removing the 2.1.79 pin, and xUnit v3 to 4.0.4 with its Visual Studio runner at 4.0.2.
- chore(release): Bump packages depending on Dapper and xUnit

### 8.3.0

- feat(Automation): Embed dotnet-outdated and add boilerplate synchronization
  > `DependencyUpgrader` finds and upgrades outdated packages with `DotNetOutdatedTool.Core`, the library behind [dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated), so no global tool is needed; central transitive pins are still upgraded in `Directory.Packages.props`. Every NuGet client library is pinned to 8.0.0 to stay aligned with `NuGet.Packaging`.
  >
  > `BoilerplateSync` brings an existing solution's boilerplate up to date by rewriting only the content between the anarchy-toolkit markers and creating missing packaged files, exposed through the new `make boilerplate_sync` target. `FileHelper.ExistingEntryPath` no longer fails when the directory is missing, which broke boilerplate comparisons for solutions lacking a packaged folder.
- feat(Automation.Build): Upgrade dependencies without the global tool and sync boilerplate
  > `UpgradeDependencies` now runs on the embedded dotnet-outdated library through `DependencyUpgrader` instead of installing and invoking the global `dotnet-outdated-tool`; `--dependency-install-tool` (`INSTALL_TOOL`) is obsolete and ignored with a warning. The tests faking the global tool are replaced by unit tests of the upgrader.
  >
  > The new `SyncBoilerplate` target lets a solution adopt the newest packaged boilerplate after the initial bootstrap, rewriting the anarchy-toolkit blocks and adding missing files, with a dry-run mode.
- feat(Automation.Build.Cli): Add self-upgrade and the upgrade command
  > Each command first checks the tool's NuGet sources for a newer `anarchy-toolkit` and offers to update, not now, or ignore that version (remembered under `$DOTNET_CLI_HOME/.dotnet/anarchy-toolkit`). Accepting updates the global, tool-path or local tool and re-runs the command; lookup failures only print a short note, and CI or `ANARCHY_TOOLKIT_NO_UPDATE_CHECK=1` skip the check.
  >
  > `anarchy-toolkit upgrade` lists newer `Anarchy.Toolkit.*` packages through the embedded dotnet-outdated library, upgrades the selected ones, then offers to re-synchronize the boilerplate's anarchy-toolkit blocks; `--dry-run`, `--yes`, `--skip-packages` and `--skip-boilerplate` control it.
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
- feat(Runtime.Cli): Add console-application hosting with commands and guided prompts
  > New package for command-line applications: CliEntryPoint.RunAsync composes ICliCommand implementations from a
  > dependency-injection module, dispatches them with --help, and maps failures and Ctrl+C to CliExitCode values.
  > IWizardPrompter and its Spectre.Console implementation provide questions, selections, progress and usage output.
  > The generic parts come from the anarchy-toolkit tool, which now builds on this package.
- refactor(Automation.Build.Cli): Build the anarchy-toolkit host on Runtime.Cli
  > The tool keeps its commands and output; its prompter is IToolPrompter, extending the generic Runtime.Cli prompter
  > with the banner, help, plan and scaffold views, and its exit codes come from CliExitCode. The package ships only as a
  > .NET tool, so the renamed types have no library consumers.
- feat(Automation): Add the Cli application kind
  > ApplicationKind.Cli generates an Apps/Cli/<Name> executable on Runtime.Cli: an entry point calling
  > CliEntryPoint.RunAsync, a startup registering a sample hello command, and a README. Container, Lambda and Swagger
  > options are rejected with UnsupportedCliApplicationOptionException, and no web dependency-injection test is generated.
  >
  > src/Apps/Cli joins the default folder-mode application folders; solutions that saved an explicit applicationFolders
  > list add it to scaffold CLI apps. Presets do not apply to CLI apps, which have no ModuleLibBootstrap line.
- feat(Automation.Build.Cli): Scaffold command-line applications
  > anarchy-toolkit scaffold cli <Name> and bootstrap --cli <Name> create Runtime.Cli applications, with the wizards and
  > help listing the new kind. The tool embeds the Runtime.Cli version for scaffolding, and the generated-entry-point
  > end-to-end scenario also builds a CLI app and runs it with --help.
- docs(Automation.Build): List src/Apps/Cli in the layering preferences example
- feat(Automation): Add a root AGENTS.md and README map when installing agent skills
  > 'SolutionGuideFiles' writes AGENTS.md, explaining the toolkit's role in the solution to coding agents, and a README.md
  > mapping the project READMEs, each only when the solution has none. Bootstrap with skills writes them once the projects
  > exist; scaffolding applications refreshes only the README's marked map and never touches a README without it.
- feat(Automation.Build): Add the root AGENTS.md and README map when SetupBoilerplate installs skills
- feat(Automation.Build.Cli): Add the root AGENTS.md and README map when installing skills

### 8.0.0

- feat(Automation)!: Scaffold test suites, single-app prefix layouts and multi-trigger Lambda APIs
  > - `anarchy-toolkit scaffold tests <kind> --for <project>` adds a source project reference and its mirrored test folder; generated web applications get dependency-injection tests.
  > - Prefix single-app bootstraps generate one `Apps.<name>` project without a separate Runtime library; `tests/Common` references it, or the outermost library.
  > - API Lambda handlers serve REST API, HTTP API v2 and Application Load Balancer triggers; entry points add the Systems Manager Parameter Store once when they reference `Bootstrap.Aws`.
  > - Worker correlation options, shared auth settings for web applications only, and release notes that render commit bodies as blockquotes.
  >
  > BREAKING CHANGE: generated Lambda handler names and the container Parameter Store configuration differ from earlier scaffolds.
- feat(Automation): Reference later single-app scaffolds from the Common test project
- fix(Automation.Build.Cli): Resolve nested symlinks when discovering generated web applications
  > Build every generated entry point through one solution, with the worker packages the scaffolder adds, and cover the new single-app preference default.
- feat(Automation.Build): Apply baseline-relative mixed-severity release plans
  > `make release_bump RELEASE_PLAN='A=major,B=minor' RELEASE_BASE=<ref>` gives each dependent the strongest bump reaching it, keeps sufficient earlier bumps and rejects insufficient ones before writing.

### 7.0.0

- **Breaking:** follows `Automation`: single-app solutions on the Runtime layer, named after their application's type, the `solution.mk` and `application.mk` make targets, and templates needing `Bootstrap` 2.2.0, `Runtime.Web` 3.1.0 and `Runtime.Web.Ui` 4.0.0.
- The bootstrap wizard asks every kind of solution for an optional organization namespace prefix, saved as `scaffolding.namespacePrefix` with the preferences.

### 6.0.0

- **Breaking:** follows `Automation` (heartbeat by default, `scaffolding.appSettings` saved only on request).
- Add `--root-namespace`, `--namespace-prefix`, `--preset`, `scaffold job --container` and `skills install --preset`.
- **Breaking:** follows `Automation`: single `EntryPoint`s, a local fake auth service for UIs, and single-app projects named after their folder (`scaffold` names the single application itself).
- Add the "Packages" solution kind to the wizard and `--layout packages`, with an optional organization namespace prefix.

### 5.0.0

- The UI wizard chooses the local or container host for its single generated entry point.
- **Breaking (generated output):** the UI wizards ask "Which entry point should the UI use?" (simplified local web host by default, or extended container support), and `scaffold ui --container` selects the container host; UIs get a single `EntryPoint.cs` instead of `EntryPointLocal.cs` and `EntryPointContainer.cs`.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Runtime)!: Add hosting health workers and UI extensibility
- feat(Automation)!: Improve scaffolds build helpers and skills
- feat(Testing): Extend mock server and AWS test helpers
- build(solution): Register cache packages and update tooling

### 4.1.0

- Fix selection prompts to preselect their first choice, including value types; bootstrapping a supported monorepo selects the documented shared-settings default when Enter is pressed.
- Add spacing and color to interactive prompts and help, and print unwrapped plain-text help when output is non-interactive.
- Separate bootstrap into numbered phases and provide a heading for each application.
- Use the solution name for new build-host namespaces and generate shared build and documentation settings (from `Anarchy.Toolkit.Automation` 4.0.1); existing solutions are unchanged.
- Fix the generated build host's missing extension import and namespace (from `Anarchy.Toolkit.Automation` 4.0.1).

### 4.0.0

- **Breaking:** `bootstrap` and `scaffold` create `Apps`-layer solutions with test projects, shared settings and opt-in technologies (from `Anarchy.Toolkit.Automation` 4.0.0).
- New flags: `--no-tests`, `--with-mock-server`, `--isolated-app-settings`, `--swagger`/`--no-swagger`; the wizard asks about Swagger and its theme for each API.

### 3.0.0

- Breaking: scaffold jobs as runnable workers by default; `--job-mode once` selects a one-shot job.
- Ask for optional container and Lambda entry points in application wizards, with corresponding non-interactive flags.

### 2.1.0

- Update embedded Web package versions and dependent package references.

### 2.0.1

- Updated the Automation dependencies for their bundled telemetry guidance.

### 2.0.0

- Breaking: Generate release entries in each package's `RELEASE-NOTES.md` instead of its README.
- fix(Automation.Build): Handle Windows directory containment
- fix(Web): Support Windows paths and host architecture
- chore(build): Format package release notes property

### 1.0.0

- New package identity, renamed from `Anarchy.Toolkit.Build.Cli.Tool`; versions below are historical releases under that package ID.
- Add optional root preferences and `config show/set/unset/configure`; bootstrap/scaffold save selected preferences only when explicitly requested or after wizard consent (default No).
- Establish adopter organization conventions and allow non-interactive bootstrap to select folder-based or prefix-based layering.
- Resolve layering from explicit arguments, saved overrides, then the documented folder baseline without inference or a required config file; support both positive and negative Swagger-theme overrides.
- Scaffold APIs and jobs with provider-neutral application telemetry.

### Historical releases under `Anarchy.Toolkit.Build.Cli.Tool`

### 3.3.0

- docs(conventions): separate adopter recommendations from contributor rules
- feat(Build.Cli): ship the conventions and onboarding guides in the agent skills

### 3.2.0

- fix(Build.Cli): pack the boilerplate at its source paths
- feat(Build.Cli): ship a generic .gitignore synced through a managed block
- feat(Build.Cli): show, diff and dry-run the boilerplate before installing it
- feat(Build.Cli): keep the packaged .editorconfig in a managed block
- docs(mock-server): add a guide covering recording and migrating from MockServer
- feat(Build.Cli): ship adoption and runtime composition skills

### 3.1.0

- feat(Build.Cli): add opt-in agent skills to the boilerplate
- feat(Build.Fallout): validate and sync agent skills
- feat(Build.Cli.Tool): install agent skills from the CLI
- fix(Build.Cli): print a plain title on narrow terminals
- fix(Build.Cli): keep shell completion working for including Makefiles

### 3.0.0

- refactor(Web.Ui)!: make the cookie session an opt-in add-on
- feat(Build.Fallout): run the mock server with or without its UI

### 2.6.2

- fix(Web.Ui): serve static web assets of unpublished builds outside Development

### 2.6.1

- docs(packages): identify each package's pillar and layer
- build(packages): attribute the copyright to Leandro Melão Medeiros
- build: relicense under Apache-2.0 and update the package metadata
- fix(mock-server): default to port 6001, which browsers allow

### 2.6.0

- build(deps): upgrade Swashbuckle.AspNetCore to 11.0.1 and Microsoft.OpenApi to 3.11.1
- feat(Web): serve OpenAPI 3.2 and theme Swagger UI with a light and dark Anarchy theme
- feat(Web.Ui): align the UI theme with the documentation and add dark mode
- feat(Build.Cli): scaffold APIs without the Swagger theme and UIs with the logo and theme toggle
- feat(Build.Cli.Tool): add the --no-swagger-theme flag to scaffold api

### 2.3.1

- docs: expand XML docblocks across all projects for the DocFX API reference

### 2.3.0

- feat(Build.Fallout): add IApiReferenceBuild generating a DocFX API reference from the compiled assemblies

### 2.2.0

- Generated solutions reference `Anarchy.Toolkit.Build.Fallout` 3.2.0 and `Anarchy.Toolkit.Web`/`Anarchy.Toolkit.Web.Ui` 1.0.7, and get the `Anarchy.Toolkit.Build.Cli` 1.2.1 SDK installation and `DOTNET_EXE` fixes in their scripts.

### 2.1.0

- Prints its banner through `Anarchy.Toolkit.Build.Cli` 1.2.0's `ConsoleBannerOptions` (still always Anarchy's), and generated solutions reference `Anarchy.Toolkit.Build.Fallout` 3.1.0.

### 2.0.0

- feat(Build.Fallout): replace AWS release flows with Docker and container builds

### 1.0.0

- Introduced the `anarchy-toolkit` tool with the `bootstrap` and `scaffold` commands, configurable layering, and API, job and UI templates.
- Add `monorepo` and `single-app` layout presets, a one-or-several-applications bootstrap choice, and effective preference-source reporting.
- Add `scaffold library` and `scaffold tests` with dry-run previews, opt-in layout saving and configured test-kind aliases.
