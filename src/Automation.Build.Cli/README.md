# Anarchy.Toolkit.Automation.Build.Cli

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Build Ecosystem](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Automation · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

The `anarchy-toolkit` .NET global tool: bootstrap Anarchy-based solutions and scaffold APIs, jobs, UIs and command-line applications into them.

After the package is published to your configured NuGet feed, install and run it:

```bash
dotnet tool install --global Anarchy.Toolkit.Automation.Build.Cli
anarchy-toolkit
```

Without a command (or with `--help`), the tool shows its usage, titled with the tool's version. `anarchy-toolkit --version` prints only the version (the package version, without the `+commit` suffix) and exits with 0. Interactive help uses color and spacing; redirected output is plain text, with each command on its own line for scripts and agents. Every command starts by printing Anarchy's logo, the same as `scripts/console/banner.sh` (wide on terminals of 116 columns or more, compact from 66, a plain title on narrower ones); it is omitted when the output is redirected.

| Command | What it does |
|---|---|
| `anarchy-toolkit bootstrap` | Guided setup of a new solution. |
| `anarchy-toolkit bootstrap <name> [--output <dir>] [--cli <Name>] [--with-skills] [--layout monorepo\|single-app] [--application-folder <name>] [--root-namespace <Ns>] [--namespace-prefix <Prefix>] [--preset <path\|id[@version]>]... [layout options] [--save-preferences]` | Creates a solution without prompts, in an empty or new directory (default: the current one), optionally with a command-line application (`--cli <Name>`), agent skills and explicit preference saving. `monorepo` is the current baseline; `single-app` selects one application layout (`src/<folder>/<folder>.csproj` in folder mode or `Apps.<name>` in prefix mode); `packages` creates a package monorepo (prefix layering, one package per layer, no applications). |
| `anarchy-toolkit scaffold` | Guided addition of an API, job, UI, CLI or test project to the current solution. |
| `anarchy-toolkit scaffold api\|job\|ui\|cli <Name> [--layout monorepo\|single-app] [--application-folder <name>] [layout options] [--save-preferences]` | Adds one without prompts; a preset applies to this operation, and saving selected preferences is opt-in. |
| `anarchy-toolkit scaffold library <Name> --layer <Layer> [layout options] [--dry-run] [--save-preferences]` | Adds a library project in a configured layer, referencing the next lower project when present. |
| `anarchy-toolkit scaffold tests [unit\|integration\|endtoend] [--dry-run] [--save-preferences]` | Adds the shared test project for a kind; without a kind, the wizard asks. Honors Fallout `TestKindAliases` and the optional `tests.kindAliases` preference. |
| `anarchy-toolkit scaffold api <Name> [--swagger\|--no-swagger] [--swagger-theme\|--no-swagger-theme] [--save-preferences]` | Adds an API; `--no-swagger` leaves Swagger out, and the theme flags explicitly select the Swagger theme. Saving preferences is opt-in. |
| `anarchy-toolkit config show\|set\|unset\|configure` | Inspect saved versus effective preferences, set or clear a typed JSON override, or interactively edit preferences. |
| `anarchy-toolkit skills install [--output <dir>] [--preset <reference>]` | Installs the toolkit's agent skills, and those of the given presets, into `.agents/skills` of the solution found from the current directory (or `<dir>`). |
| `anarchy-toolkit boilerplate list` | Lists the packaged boilerplate files (Makefile, scripts, settings files, agent skills). |
| `anarchy-toolkit boilerplate show <path>` | Prints a packaged file without installing it. |
| `anarchy-toolkit boilerplate diff [<path>...]` | Prints a unified diff from the solution's copies to the packaged files (`missing:` or `identical:` otherwise); exits with `1` when any file is missing or differs. Folders such as `scripts` select every file below them. Managed files (`.gitignore`, `.editorconfig`, `.gitattributes`, `Makefile`, `scripts/make/**/*.mk`, `scripts/**/*.sh`, `scripts/**/*.ps1`, `scripts/**/*.env`, `nuget.config`, `SonarLint.xml`) that hold a managed block only compare the block. |
| `anarchy-toolkit upgrade [--yes] [--dry-run] [--skip-packages] [--skip-boilerplate]` | Brings the solution to the latest Anarchy: lists newer `Anarchy.Toolkit.*` packages and upgrades those you select, then offers to re-synchronize the boilerplate (rewriting only the content between the `anarchy-toolkit` markers and adding missing packaged files). |

## Upgrade

`upgrade` finds the solution from the current directory, restores it and looks up newer `Anarchy.Toolkit.*` versions on
the solution's NuGet sources with the embedded [dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated)
library (any version, including a new major). You pick the packages to upgrade; their central versions (or project
references) are rewritten and the solution is restored, so transitive toolkit packages follow. It then shows the
boilerplate changes of this tool's version and asks before rewriting the `anarchy-toolkit` blocks and creating missing
files; files without markers are reported and left alone, and so are the paths listed in the `boilerplate.preserve`
preference (`anarchy-toolkit config set boilerplate.preserve '["Makefile", "scripts/make/"]'`). `--dry-run` writes nothing; `--yes` applies everything without
prompting; without a terminal and without `--yes`, nothing is written. Review the diff, then `make compile` and the
tests, and read the upgraded packages' release notes. Update the tool first so its boilerplate is the newest.

## Self-update

Each command first checks the tool's NuGet sources for a newer `anarchy-toolkit` (a few seconds at most). When there is
one, you choose **Yes** (update the global, tool-path or local tool and re-run the same command on the new version),
**Not now**, or **Ignore this version** (remembered in `$DOTNET_CLI_HOME/.dotnet/anarchy-toolkit/settings.json`, the user
profile when `DOTNET_CLI_HOME` is unset, until a newer version is published). If NuGet cannot be reached, a short note is
printed and the command continues. Without a terminal, the update command is only printed; on Windows, a global or
tool-path update is printed rather than run, since the running tool is locked. The check is skipped on CI and when
`ANARCHY_TOOLKIT_NO_UPDATE_CHECK=1`.

## Bootstrap

The wizard separates solution, layout, applications, settings/tooling and review into five numbered steps. Each named
application gets its own heading while its options are selected. It asks for:

1. the solution name and output directory (default: the solution name under the current directory), which must be empty or not yet exist;
2. whether it will contain one application or several, before asking about the layering mode, and an optional organization namespace prefix (e.g. `Acme` for `Acme.Shop.*` namespaces and assembly names), saved as `scaffolding.namespacePrefix` when you save the preferences;
3. for one application, its kind and project name, named after its type by default (`WebApi`, `WebUi`, `Cli` or `Worker`; `App` is refused, since macOS will not run an executable ending in `.App`); for several, which application kinds to start with and a name for each, as many as you like;
4. how `make check_layering` finds each project's layer (see below);
5. the layers, innermost first. A library project is created per layer but `Apps`, each referencing the one below it;
6. in a supported monorepo layout, shared or isolated application settings (default: shared);
7. whether to create the test projects (default: yes), a mock server (default: no), and install agent skills (default: no);
8. whether to save selected automation preferences (default: no).

It then shows the plan, including each web application's local ports, and asks for confirmation before writing anything. Every solution also contains an Anarchy build host, Makefile and scripts. Preferences are not saved unless selected in the wizard or requested with `--save-preferences`; a no-save bootstrap remains fully usable with the defaults or repeated explicit layout arguments. Package versions are always managed centrally: the root `Directory.Packages.props` sets `ManagePackageVersionsCentrally` and pins each toolkit package the solution uses, and the projects' `PackageReference`s carry no versions. Existing files are never overwritten; if a failure occurs after generation starts, inspect the destination before retrying.

### Layering

| | By folder (default) | By name prefix |
|---|---|---|
| Libraries | `src/Library/<Layer>/<Layer>.csproj` | `src/Library.<Layer>/Library.<Layer>.csproj` |
| API | `src/Apps/Apis/<Name>`, namespace `<Solution>.Apps.Apis.<Name>` | `src/Apps.Api.<Name>` |
| Job | `src/Apps/Jobs/<Name>`, namespace `<Solution>.Apps.Jobs.<Name>` | `src/Apps.Job.<Name>` |
| UI | `src/Apps/Ui/<Name>`, namespace `<Solution>.Apps.Ui.<Name>` | `src/Apps.Ui.<Name>` |
| CLI | `src/Apps/Cli/<Name>`, namespace `<Solution>.Apps.Cli.<Name>` | `src/Apps.Cli.<Name>` |

The default layers are `Core < Infrastructure < Bootstrap < Runtime < Apps`. APIs, jobs, UIs and CLIs belong to the `Apps` layer, which has no library project: applications reference the `Runtime` library. The effective layout resolves explicit operation arguments, optional saved values in the root `.anarchy-toolkit.json`, then the in-code baseline: folder mode under `src/Library`, standard app folders and standard layers. The mode is never inferred and no preferences file is required. With `--save-preferences`, bootstrap or scaffold persists only deliberately selected preferences; interactive save consent defaults to No. See the [unified schema](https://anarchy-io.github.io/anarchy-toolkit/schemas/anarchy-toolkit.schema.json) and [preferences guide](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-preferences.html).

`--layout monorepo` selects that baseline. `--layout single-app` uses folder mode with `libraryRoot` equal to the checked root (`src` by default) and the layers `Core`, `Infrastructure`, `Bootstrap` and `Runtime`, with one application folder mapped to the final `Runtime` layer. The application is that layer's only project, named after its folder and by default after its type: `src/WebApi/WebApi.csproj`, `src/WebUi/WebUi.csproj`, `src/Cli/Cli.csproj` or `src/Worker/Worker.csproj`; pass `--application-folder` to choose another name (`App` is refused: macOS will not run an executable ending in `.App`). Its settings (`AppSettings`, `ModuleAppSettings`) and a UI's fake auth service go to the `Infrastructure` and `Bootstrap` libraries, and every library and test project gets a `README.md`. A single-app layout can also use prefix mode: `--application-folder` supplies the runtime/application name, and the outer project is `Apps.<name>` with no separate `Library.Runtime` project. This single-app intent and name are explicit; use `--save-preferences` to persist them, otherwise follow the suggested commands with the layout arguments. Explicit `--layering-root`, `--layering-layers`, `--layering-library-root`, and `--layering-application-folders` further customize either preset. In a monorepo every application kind belongs to the `Apps` layer; a single-app layout accepts one API, job, UI or CLI.

### Applications

| Kind | Built on |
|---|---|
| API | `Anarchy.Toolkit.Runtime.Web` (`Anarchy.Toolkit.Runtime.Web.Aws` with `--lambda-api`): REST API with JWT authorization and a `/ping` endpoint |
| Job | `Anarchy.Toolkit.Runtime` (`Anarchy.Toolkit.Runtime.Aws` with `--lambda-event`): job entry point and service |
| UI | `Anarchy.Toolkit.Runtime.Web.Ui`: Blazor UI with cookie-session login and a home page; locally it signs in against a fake auth service (`Runtime/FakeAuth`) that accepts any credentials, and implementing real authentication is up to you |
| CLI | `Anarchy.Toolkit.Runtime.Cli`: command-line executable whose `EntryPoint` returns `CliEntryPoint.RunAsync<Startup>(args)`, with a sample `hello` command registered by `AddCliCommand`; no web host, health endpoint, container, Lambda or Swagger |

Applications are not packable, so `Pack` ignores them. Web applications get local ports from 5000 upwards, two per application, skipping ports already used in legacy `Program.cs` and explicit `EntryPointLocal.cs` and `EntryPoint.cs` files. In folder layering mode startup classes use `<ProjectName>Startup`; prefix mode retains `Startup` or `JobStartup`. Review each application's settings (auth service URLs, client IDs and scopes) before running it.

APIs, UIs and worker jobs have a single root-level `EntryPoint`. It runs the local web (or worker) host; with `--container` ("Extended (container support)" in the wizard), a web `EntryPoint` runs the container host instead when `RUNTIME_HOST` is `container`. One-shot jobs keep an `EntryPointLocal`, and Lambda handlers live in `EntryPointLambda`. The guided wizards offer applicable optional hosts; named commands do not prompt:

```bash
anarchy-toolkit scaffold api Orders --container --lambda-api
anarchy-toolkit scaffold api Export --lambda-api --response-streaming
anarchy-toolkit scaffold ui Admin --container
anarchy-toolkit scaffold job Reports --job-mode once --lambda-event
anarchy-toolkit scaffold job Processor --job-mode worker
anarchy-toolkit scaffold cli Admin
```

`--response-streaming` requires `--lambda-api`. It adds `EntryPointLambdaStreaming` for a separate streaming function built from the same API assembly. See [response streaming](../Runtime.Web.Aws/README.md#response-streaming) for handler and deployment details.

A CLI application has no web host: `--container`, `--lambda-api`, `--lambda-event` and the Swagger flags are rejected for it, and its wizard asks no entry-point questions. Run it with `dotnet run --project <project> -- --help` to list its commands; register more with `AddCliCommand<TCommand>()` in its startup (see the [Runtime.Cli package README](../Runtime.Cli/README.md)). It gets no generated DI validation test.

Jobs default to a long-running worker; `once` runs the service once and exits. The scheduled Lambda handler invokes the same scoped service and does not start the worker. Deploy it with the generated assembly/type/handler string; scheduling is configured in your cloud infrastructure. For SQS, adapt the handler to accept `SQSEvent`, configure Lambda JSON serialization and an event-source mapping, process each message in its own scope, and return `SQSBatchResponse` with individual failures when partial-batch reporting is enabled. `Anarchy.Toolkit.Infrastructure.Messaging.Aws` offers inbound-message mapping; no SQS dependency is added unless you choose it.

Web containers use `RUNTIME_HOST=container` and `PORT` (default 3000), listen on all interfaces, and expose `/health/instance`. Their forwarded-header settings trust the upstream network; restrict access to trusted proxies or customize the configuration. The generated API Lambda uses the multi-trigger base: choose `RestApiHandlerAsync`, `HttpApiV2HandlerAsync` or `AlbHandlerAsync` for the deployment trigger. Existing deployments using `FunctionHandlerAsync` must update their handler when adopting the new template. Interactive-server Blazor needs persistent connections, so UI Lambda is not offered: deploy UIs to AWS EC2 or ECS, or Azure virtual machines or Azure Container Apps instead. Configure WebSockets and connection affinity or an appropriate shared backplane when scaling. `ASPNETCORE_ENVIRONMENT` and `DOTNET_ENVIRONMENT` control application configuration independently of `RUNTIME_HOST`; set them explicitly for local development and CI.

### Scaffold libraries and test suites

Add a library project to an existing layer or scaffold the shared test project for one test kind:

```bash
anarchy-toolkit scaffold library Orders --layer Core
anarchy-toolkit scaffold library Postgres --layer Infrastructure --dry-run
anarchy-toolkit scaffold tests unit
anarchy-toolkit scaffold tests endtoend --layout monorepo --save-preferences
```

Folder mode places libraries below the effective `libraryRoot`; prefix mode uses `<Layer>.<Name>` under the checked
root. The new library references the immediately lower layer's project if it exists. Test projects go below the
effective test root (`TestsRoot`, then saved `build.testsRoot`, then `tests`) and use the canonical kind name or its
configured `TestKindAliases` name. The generated project inherits shared settings from `Directory.Build.props` in that
test root. `--dry-run` reports the project and solution changes without writing files or preferences. `--save-preferences`
is opt-in and persists only layout values explicitly selected for the operation.

Library names may be dotted, such as `scaffold library Telemetry.MonitoringEvents --layer Infrastructure`: each
dot-separated segment holds only letters and digits and starts with a letter, upper-case after the first dot. The
full name becomes the folder, project, assembly and root namespace: `src/Library.Infrastructure.Telemetry.MonitoringEvents`
by prefix, `src/Infrastructure.Telemetry.MonitoringEvents` in a package monorepo and
`<libraryRoot>/Infrastructure/Telemetry.MonitoringEvents` by folder. Never include the layer in the name; `--layer` is
always required. Application names (`scaffold api`, `job`, `ui`, `cli`) stay undotted.

In folder mode, the CLI excludes named child projects from the layer project's SDK default items, including the child
projects' generated `obj` sources. For a previously scaffolded library, or if the CLI reports a custom layer project
needs review, add `<DefaultItemExcludes>$(DefaultItemExcludes);Orders/**/*</DefaultItemExcludes>` in a property group
of the parent project, replacing `Orders` with the child directory. Review any explicit `Compile Include` patterns
that select child sources; default item exclusions don't affect those patterns.

## Scaffold

Run `anarchy-toolkit scaffold` anywhere inside a solution created by `bootstrap` (or any solution whose `.fallout/parameters.json` names its solution file). It uses explicit arguments, saved preferences and then defaults; it does not require `.anarchy-toolkit.json` or infer a layout. It refuses names already used by a project and adds the new application to the solution.

It follows the solution's package management. When the nearest `Directory.Packages.props` above the new project enables central package management (in that file or in `Directory.Build.props`), the package version is added there as a `PackageVersion`, unless the package is already pinned, in which case the existing version is kept, and the project's reference is unversioned. Otherwise the reference carries the version.

When an integration or end-to-end project is present, web scaffolds add an opt-in DI validation test and its references. Conflicting test files or incompatible test projects are reported instead of overwritten. Job-only shared settings omit the auth-service capability; later web scaffolds add it without replacing the existing settings when those settings support extension.

Generated APIs include Swagger: they reference `Anarchy.Toolkit.Runtime.Web.Swagger` (pinned in `Directory.Packages.props` under central package management) and call `AddToolkitSwagger` in their startup. The `scaffolding.swagger` preference controls the default; `--no-swagger` (or `--swagger`) overrides it for one scaffold operation, and the wizard asks "Include Swagger?". With Swagger, generated APIs use the toolkit's default Swagger UI theme (see the [Runtime.Web.Swagger package README](../Runtime.Web.Swagger/README.md#swagger-ui-theme)). The `scaffolding.swaggerTheme` preference controls the default. `--swagger-theme` and `--no-swagger-theme` explicitly enable or disable it for one scaffold operation, overriding a saved choice; they cannot be combined with `--no-swagger`.

`--root-namespace` and `--namespace-prefix` (on `bootstrap` and `scaffold`) set the root of the generated namespaces;
they are saved as `scaffolding.rootNamespace` and `scaffolding.namespacePrefix` only with `--save-preferences`. The prefix
is joined to the root with a dot and never de-duplicated, so do not repeat it in the root (`Acme` + `Acme.Orders` gives `Acme.Acme.Orders`).
`scaffold job --container` generates a worker that serves its health endpoints in process on `PORT` (default 3000),
without systemd. Jobs register the heartbeat (`AddHeartbeat`, from `Anarchy.Toolkit.Runtime.Workers`) unless
`workers.heartbeat` is `false`. Container jobs save `workers.health = inProcess` only when `--save-preferences` is supplied;
the saved value does not select future hosts. Applications referencing `Bootstrap.Aws`, including container applications,
load Systems Manager Parameter Store with one call per entry point, from `aws.parameterStorePaths` (default: the path derived
from the application name, optional).

### Presets

`bootstrap --preset <path|id[@version]>` applies a company preset: an `anarchy-preset.json` manifest with preferences,
NuGet sources (written into `nuget.config`'s managed block, never with credentials), packages per application kind,
modules applied before the toolkit's, host-builder lines, the build host's packages, base type and components, files
and skills. The references are saved as the top-level `presets` preference, so later `scaffold` commands apply the same
modules, lines and packages. See [Presets](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-preferences.html#presets).

To install a preset package, create `PresetRestore.csproj` in a throwaway directory outside the solution, substituting
its ID and version:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="Preset.Package" Version="1.0.0" /></ItemGroup>
</Project>
```

Restore it against the feed, then bootstrap (replace the feed URL and package ID):

```bash
dotnet restore PresetRestore.csproj --source "<feed-url>"
anarchy-toolkit bootstrap MyApp --output ./MyApp --preset Preset.Package
```

Add further `--source` options for dependency feeds if needed. The CLI does not download packages; restore and bootstrap
must use the same global packages folder (`NUGET_PACKAGES`, else `~/.nuget/packages`). If NuGet config redirects that
folder, set `NUGET_PACKAGES` for both commands. Pin a version with `--preset Preset.Package@1.0.0`, or use
`--preset <folder>` for a folder containing `anarchy-preset.json` without a package restore. Keep feed credentials outside
the preset.

### Preference commands

```bash
anarchy-toolkit config show
anarchy-toolkit config set build.configuration '"Release"'
anarchy-toolkit config unset build.configuration
anarchy-toolkit config configure
```

`set` takes a `section.property` and a JSON value, merges only that value and preserves unrelated preferences; `unset`
removes the saved override. Both validate before an atomic write. `show` lists effective values with their source
(`saved value` or `in-code default`) without creating a file. It cannot show parameters from a separate build invocation;
the Fallout build's `ShowAnarchyPreferences` target labels active layering parameters when they are passed to it. The interactive wizard previews and asks
before writing. There is no automatic config save. See the [preference inventory and build/Make equivalents](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-preferences.html).

## Boilerplate

The `boilerplate` commands print plain text, without the banner, so scripts and agents can read the packaged files of this tool's version before deciding what to install: `make boilerplate DRY_RUN=true` then shows what an install would create, keep, update or refuse, and `make boilerplate_diff` does the same comparison as `boilerplate diff` through the solution's build.

## Agent skills

`skills install` (and `bootstrap --with-skills`) copies the toolkit's [Agent Skills](https://agentskills.io/) to `.agents/skills`: `anarchy`, the entry point with this tool's commands and the rules; `anarchy-adopt`, for first-time adoption and initial repository setup; `anarchy-compose`, for modules, settings, health reports and workers; `anarchy-conventions`, the recommended coding conventions with the values and decisions behind them and how to opt out; and `anarchy-develop`, `anarchy-environment`, `anarchy-release` and `anarchy-maintenance`. Existing files are never overwritten. See [Agent skills](../Automation.Build/README.md#agent-skills) for keeping them in step with the solution's Makefiles.

## Requirements

The .NET 10 SDK is required to generate and build solutions. The generated projects reference the `Anarchy.Toolkit.Automation.Build`, `Anarchy.Toolkit.Runtime`, `Anarchy.Toolkit.Runtime.Web`, `Anarchy.Toolkit.Runtime.Web.Ui` and, when chosen, `Anarchy.Toolkit.Runtime.Aws`, `Anarchy.Toolkit.Runtime.Web.Aws`, `Anarchy.Toolkit.Runtime.Web.Swagger` and test-kit versions this tool was built with, which must be available on a configured NuGet feed. The generated `nuget.config` uses nuget.org by default; adjust it if using a private feed.

When releasing the tool, publish those packages first and wait for them to be available on the feed. A .NET tool declares no NuGet dependencies, so package dependency ordering alone does not enforce this.

To try the build (Bash and Make required):

```bash
cd MyApp
make compile
make check_layering
```

The bootstrapping and scaffolding live in [`Anarchy.Toolkit.Automation`](../Automation/README.md); see the [automation build package README](../Automation.Build/README.md) for the build targets.

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Spectre.Console](https://www.nuget.org/packages/Spectre.Console) | The wizards, prompts and banner | No: a .NET tool, not a library |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.

## Add tests for a source project

Pass `--for` with a `.csproj` path under the solution's `src/` directory to add that project to a test kind:

```bash
anarchy-toolkit scaffold tests unit --for src/Infrastructure.Persistence/Infrastructure.Persistence.csproj
```

The command adds an idempotent project reference from `tests/Unit/Unit.csproj` to the source project, adds a reference to
`tests/Common/Common.csproj` when needed, and creates the source project's mirror folder under `tests/Unit` (one folder
per dot-separated project-name segment). If the test-kind project already exists, the command extends it in place and
can be rerun safely; `--for` requires the test and common project files to exist and does not create project files.
