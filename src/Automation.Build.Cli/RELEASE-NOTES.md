## Releases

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
