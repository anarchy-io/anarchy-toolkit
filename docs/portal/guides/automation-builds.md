# Anarchy Automation Builds

`Anarchy.Toolkit.Automation.Build` (`src/Automation.Build`) holds the toolkit's reusable build components. They are distributed as a package so that every repository uses the same targets. The toolkit's own `./build` project consumes them as well.

## Using it

A build project is a `partial` class that implements the components it needs; anything specific to the repository goes in its own `Build.*.cs` files:

```csharp
using Anarchy.Toolkit.Automation.Build.Component;
using Anarchy.Toolkit.Automation.Build.Core.Entity.Build;
using Anarchy.Toolkit.Automation.Build.Infrastructure.Extension;
using Fallout.Common.CI;
using Fallout.Common.Tools.DotNet;

namespace Build;

[ShutdownDotNetAfterServerBuild]
[DotNetVerbosityMapping]
internal sealed partial class Build : AnarchyBuild, IStandardBuild, ILayeringBuild, IContainerBuild
{
    public IReadOnlyCollection<Artifact> Artifacts => [ /* see "Artifacts" */ ];

    public string ContainerRegistry => "123456789012.dkr.ecr.eu-west-1.amazonaws.com";

    public static int Main() => Execute<Build>(x => x.As<IDefaultBuild>().Clean);
}
```

Reference the package (`<PackageReference Include="Anarchy.Toolkit.Automation.Build" />`) from `build/_build.csproj`. The package carries a `buildTransitive` targets file that selects compatible `NuGet.*` assemblies from the installed SDK where appropriate. A `ProjectReference`, as the toolkit's own build uses, does not import it automatically: import `buildTransitive/Anarchy.Toolkit.Automation.Build.targets` from `build/Directory.Build.targets`.

### Coming from another build tool

The build engine is [Fallout](https://fallout.build/), a continuation of the [NUKE](https://nuke.build/) build model, so a repository that already has a build can bring its targets along. Neither route is automatic, and neither is guaranteed to work for every target: test the result before you rely on it for a pipeline.

- **NUKE.** Targets and components written for NUKE can sit next to the toolkit's components in the same build class through Fallout's NUKE interoperability. For example, a small NUKE build might be:

  ```csharp
  using Nuke.Common;
  using static Nuke.Common.Tools.DotNet.DotNetTasks;

  class Build : NukeBuild
  {
      [Solution] readonly Solution Solution;
      Target Compile => _ => _.Executes(() => DotNetBuild(s => s.SetProjectFile(Solution)));
      public static int Main() => Execute<Build>(x => x.Compile);
  }
  ```

  In a toolkit build, `IStandardBuild` supplies that common target and its restore/build settings:

  ```csharp
  using Anarchy.Toolkit.Automation.Build.Component;
  using Anarchy.Toolkit.Automation.Build.Core.Entity.Build;
  using Anarchy.Toolkit.Automation.Build.Infrastructure.Extension;

  class Build : AnarchyBuild, IStandardBuild
  {
      public IReadOnlyCollection<Artifact> Artifacts => [];
      public static int Main() => Execute<Build>(x => x.As<IDefaultBuild>().Clean);
  }
  ```

  Keep custom NUKE targets alongside the interface, updating APIs that differ. A common mapping is:

  | NUKE target | Toolkit target | Provided by |
  |---|---|---|
  | `Compile` / `Restore` | `Compile` / `Restore` | `IStandardBuild` |
  | `Test` | `TestUnit`, `TestIntegration`, `TestEndToEnd` | `IStandardBuild` |
  | `Pack` / `Publish` | `Pack` / `Publish` | `INuGetBuild` |
  | Repository-specific target | Same target name, implemented in your build class | Your build |

  There is no one-to-one mapping for all NUKE APIs, component behavior or parameters. Review the [Fallout guide for NUKE users](https://docs.fallout.build/docs/migration/from-nuke), adjust what needs it and exercise each target with `dotnet run --project build/_build.csproj -- <Target> [--parameters]` before wiring it into the pipeline.
- **Cake.** Fallout's global tool can translate Cake scripts with `fallout :cake-convert`. For example, start with this `build.cake`:

  ```csharp
  var solution = "MyApp.sln";
  Task("Restore").Does(() => DotNetRestore(solution));
  Task("Compile").IsDependentOn("Restore")
      .Does(() => DotNetBuild(solution, new DotNetBuildSettings { Configuration = "Release" }));
  RunTarget(Argument("target", "Compile"));
  ```

  A reviewed conversion has the following Fallout shape (trimmed to the relevant targets):

  ```csharp
  class Build : FalloutBuild
  {
      AbsolutePath Solution => RootDirectory / "MyApp.sln";
      Target Restore => _ => _.Executes(() => DotNetRestore(s => s.SetProjectFile(Solution)));
      Target Compile => _ => _.DependsOn(Restore)
          .Executes(() => DotNetBuild(s => s.SetProjectFile(Solution).SetConfiguration("Release")));
  }
  ```

  The converter is best-effort: expect compile errors and manually fix paths, settings, tool invocations and dependency ordering. Review and test the generated build; the [Fallout Cake guide](https://docs.fallout.build/docs/introduction#coming-from-cake-) describes the conversion.

Neither the toolkit build nor a converted build carries over old deployment targets (ADR 0011). Keep deployment in a separate release host beside `build/`, or in the adopter's own `.mk` files and release pipeline.

## Components

| Component | Targets | Notes |
|---|---|---|
| `IDefaultBuild` | `Clean`, `Build` | The base of every component: solution and directory conventions, `Artifacts`, `TestFilter`/`TestingPlatformCommandLineArguments`. |
| `IVersionedBuild` | — | Adds the `--build-number` parameter. |
| `IStandardBuild` | `Restore`, `Compile`, `TestUnit`, `TestIntegration`, `TestEndToEnd`, `TestIntegrationAndEndToEnd` (opt-in: both in parallel), `TestAll` (`TestUnit`, `TestIntegration`, then `TestEndToEnd`), `Lint`, `LintFix`, `ListProjects`, `RunApp`, `RunApps`, `GenerateAppSettings`, `PullRequest` (`Lint`, `CheckLayering` when `ILayeringBuild` is implemented, and `TestAll`) | Overrides `TestsDirectory` (`tests`) and `IsTestProject` (ignores test kits under the source root). |
| `INuGetBuild` | `ListPackages`, `GenerateLocalRelease`, `ValidateLocalRelease`, `Pack`, `Publish` | Versions source projects, and packs and publishes the batch in package dependency order. |
| `IContainerBuild` | `ContainerPublishAppArtifact`, `ContainerImageBuild`, `ContainerImagePush` | Registry-neutral image flow for `--app-name`. Implement `ContainerRegistry`; image name, tag (short commit SHA), Dockerfile (`docker/Dockerfile`), artifact directory (`artifacts/Container/<app>`) and runtime have defaults. Authenticate the Docker client yourself for ECR, GHCR, ACR, Docker Hub or another registry. |
| `IDependencyMapBuild` | `GenerateDependencyMap` | Writes a static HTML page (`--dependency-map-output`, default `docs/dependency-map.html`): a Mermaid graph of project references with layering violations highlighted, Anarchy styling with a light/dark toggle, an onion of the layers (click a ring, or a group outside the chain, to zoom in on the references between its own projects; `#<Group>` in the URL opens it directly) and a table of projects, files and lines per group. Layers and groups use the effective layout resolved from build parameters, optional `.anarchy-toolkit.json` overrides, then in-code defaults; override `GetDependencyMapGroup` for other conventions. It carries no timestamp, so CI can regenerate it and commit only when it changed. |
| `IApiReferenceBuild` | `GenerateApiReference` | Builds a [DocFX](https://dotnet.github.io/docfx/) API reference site from the compiled assemblies and XML docs of the packable `src` projects (override `IsApiReferenceProject`), after `Compile`, so nothing is compiled twice. The site is configured by the `build` section of `--api-reference-config` (default `docs-api/docfx.json`), whose content should include the generated `api/**.yml` next to it; the site goes to that file's `output` (the toolkit's own writes to `artifacts/docs-api`, which CI copies into the documentation site under `api/`). Fails on DocFX errors. |
| `IBoilerplateBuild` | `SetupBoilerplate` | Creates a starter solution, folders, Makefile, scripts and configuration. Select or exclude individual items with `--boilerplate-items` / `--boilerplate-exclude`; `--append-existing` optionally syncs the managed block of the packaged settings files, `.gitattributes`, Makefile, make targets, scripts, `nuget.config` and `SonarLint.xml`, and adds the packaged test runner to an existing [`global.json`](https://learn.microsoft.com/dotnet/core/tools/global-json). `--boilerplate-dry-run` only reports what it would do. See the [package README](../packages/Automation.Build/README.md#choosing-what-to-install) for setup. |
| `IBoilerplateBuild` | `SyncBoilerplate` | After the bootstrap, adopts the newest packaged boilerplate: rewrites the content between the `anarchy-toolkit` markers and creates missing packaged files (`make boilerplate_sync [ITEMS=…] [DRY_RUN=true]`). Files without markers are reported, never overwritten. |
| `IBoilerplateBuild` | `SyncReadmeMap` | Regenerates the list of project READMEs between the `anarchy-toolkit readmes` markers of the root `README.md` (`make readme_map_sync [DRY_RUN=true]`), for projects added by hand. A README without the markers is left untouched. |
| `ILayeringBuild` | `CheckLayering` | Fails when layering is broken or the effective layout is invalid. Layout values resolve from existing build parameters, then `.anarchy-toolkit.json`, then the in-code folder baseline (`src/Library`, standard app folders and layers); a missing file or mode is valid and no layout is inferred. `ProjectReference`s with `ReferenceOutputAssembly="false"` only order the build and are ignored. Override `GetLayer` (return `null` to leave a project out) for other conventions. See the [architecture guide](architecture.md#enforcing-the-rule) and [preferences guide](automation-preferences.md). |
| `IDependencyUpgradeBuild` | `UpgradeDependencies` | Lists and optionally upgrades outdated packages, powered by the embedded [dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated) library. |
| `IGitHooksBuild` | `EnableGitHook`, `DisableGitHook`, `ShowGitHooks` | Manages local hooks; generated hooks invoke the repository's [Make](https://www.gnu.org/software/make/) targets. |
| `IAgentSkillsBuild` | `ValidateAgentSkills`, `SyncAgentSkills` | Keeps the agent skills in step with the Makefiles: targets marked with `#@` must be listed by a skill, whose commands table is generated from their `#?` comments while the rest stays hand-written. Not part of `PullRequest`: run it as a separate CI step. See [Agent skills](../packages/Automation.Build/README.md#agent-skills). |

Run `make anarchy_help` for the full list of targets and parameters, or `make anarchy TARGET="--plan"` for the execution plan.

Named Make wrappers select their own build targets. Options defined in a Makefile can use Make variable references;
values supplied on the command line or through the environment are forwarded literally. Options documented as lists,
including `TARGET` for `make anarchy`, use shell-style quoting to group arguments without running shell substitutions.

The distributed `scripts/build.anarchy.sh` launcher, and its PowerShell counterpart `scripts/build.anarchy.ps1` for Windows, reload the environment by default (the PowerShell one refreshes `PATH` from the machine and user settings). Set
`ANARCHY_RELOAD_ENV=false` to skip that step, or set `ANARCHY_LOG_LEVEL` to change the engine log level. The engine's
`FALLOUT_LOG_LEVEL` variable is a fallback when `ANARCHY_LOG_LEVEL` is unset or empty. The Bash launcher skips a
missing profile without creating it. If a profile requires syntax the Bash launcher cannot source, use
`ANARCHY_RELOAD_ENV=false` to use the environment already available to Make.

### Without Make (including Windows)

Make and the distributed shell scripts are convenient wrappers, not a requirement for the build host. From the solution
root, run any build target directly; target names use PascalCase. A target parameter can be passed in any of these
equivalent ways (matching ignores case and dashes, but not underscores):

| Source | Accepted forms (e.g. `LayeringMode`) |
|---|---|
| Command line | `--layering-mode folder`, `--LayeringMode folder`, `--layeringmode folder`, `-LayeringMode folder` |
| Environment variable | `LAYERING_MODE=folder`, `LayeringMode=folder`, `layering-mode=folder` |
| `.fallout/parameters.json` | `"LayeringMode": "folder"` |

`make anarchy_help` (or `--help`) lists the parameters in kebab case; that is only how they are printed. Saved preferences
in `.anarchy-toolkit.json` apply after all of these ([Automation Preferences](automation-preferences.md)). For example:

| Make target | Build target | Direct invocation |
|---|---|---|
| `make compile` | `Compile` | `dotnet run --project build/_build.csproj -- Compile` |
| `make test_unit` | `TestUnit` | `dotnet run --project build/_build.csproj -- TestUnit` |
| `make test_integration` / `make test_end_to_end` | `TestIntegration` / `TestEndToEnd` | Use the corresponding target name after `--`. |
| `make lint` / `make check_layering` | `Lint` / `CheckLayering` | Use the corresponding target name after `--`. |
| `make pack` | `Pack` | `dotnet run --project build/_build.csproj -- Pack` |
| `make pull_request` | `PullRequest` | `dotnet run --project build/_build.csproj -- PullRequest` |

The build runs several targets in one call, each once and in dependency order: `dotnet run --project build/_build.csproj -- Lint CheckLayering TestUnit`. `make pull_request` (`PullRequest`) chains the usual checks for you.

The mapping is the Make target's `#?` description and `make anarchy_help` tells you the complete set of build targets;
`dotnet run --project build/_build.csproj -- --help` prints the same build-host targets and parameters.

```powershell
dotnet run --project build/_build.csproj -- Compile
dotnet run --project build/_build.csproj -- TestUnit
dotnet run --project build/_build.csproj -- TestIntegration
dotnet run --project build/_build.csproj -- TestEndToEnd
dotnet run --project build/_build.csproj -- Lint
dotnet run --project build/_build.csproj -- CheckLayering
dotnet run --project build/_build.csproj -- Pack
dotnet run --project build/_build.csproj -- ContainerImageBuild --AppName Api
```

On Windows, `./scripts/build.anarchy.ps1 <Target> [--parameter value]` (PowerShell 5.1 or 7+) does the same with the
launcher's environment defaults, log level and `DOTNET_EXE` check: `./scripts/build.anarchy.ps1 Compile TestUnit`.

For example, `make lint_fix AUTO_STAGE=true` becomes
`dotnet run --project build/_build.csproj -- LintFix --AutoStageLintFixes true`. To discover the installed build's
targets and parameters, use `dotnet run --project build/_build.csproj -- --help` (the Make equivalent is
`make anarchy_help`).

These targets (`Compile`, the test targets, `Lint`, `CheckLayering` and `Pack`) run on Windows without Bash, directly or through `scripts/build.anarchy.ps1`. Every Make
target still needs GNU Make and Bash (macOS, Linux or WSL); in particular, `install`, `install_dev_env`, `install_sdk`,
`rebuild` and generated Git hooks use the distributed shell scripts. Docker-related targets additionally need the
Docker CLI/Compose; registry publishing also needs the adopter's registry login.

In Windows CI, call `scripts/build.anarchy.ps1` rather than `dotnet run --project build/_build.csproj`: it applies the
same environment defaults, log level and `DOTNET_EXE` check as local runs, and accepts several targets in one
invocation so they share restore and compilation. This repository's pull-request workflow runs its Windows checks
this way, without Make or Bash:

```yaml
- name: Windows checks
  shell: pwsh
  run: ./src/Automation/Boilerplate/scripts/build.anarchy.ps1 Lint TestUnit
```

### Container registry login

`IContainerBuild` builds and pushes the configured image but does not log in. Authenticate the Docker client before
`ContainerImagePush` (or `container_image_push`):

```sh
# Amazon ECR
aws ecr get-login-password --region <region> | docker login --username AWS --password-stdin <account>.dkr.ecr.<region>.amazonaws.com
# GitHub Container Registry (GHCR)
echo "$GHCR_TOKEN" | docker login ghcr.io -u <user> --password-stdin
# Azure Container Registry
az acr login --name <registry>
# Docker Hub
docker login
```

For Anarchy-owned images, use GHCR; ECR is an optional adopter registry. Store tokens in the host's secret store, not
in the build or preferences file.

### Local maintenance

`LintFix --auto-stage-lint-fixes true` (or `make lint_fix AUTO_STAGE=true`) re-stages only files that were already staged and had no unstaged edits before formatting. Other changes remain unstaged. It skips a file if its index entry changes during formatting; do not edit files concurrently. Without the option, linting never stages changes.

`UpgradeDependencies --dependency-version-lock Minor` lists outdated packages and asks before upgrading. It is powered by [dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated), embedded through its `DotNetOutdatedTool.Core` library, so no global tool is installed. In CI or with redirected input, nothing is upgraded without the explicit `--dependency-upgrade true` flag (Make: `UPGRADE=true`). The upgrade first updates matching literal, unconditional root central package versions, including transitive pins, then upgrades direct references and verifies the solution restore. Explicit ranges, conditional versions and nested central files may need manual attention if restore fails. A failed operation may leave partial changes; review them before committing. The NuGet feeds must be available.

`EnableGitHook --hook-dry-run true --hook-skip-test-runtime true` previews a hook; omit dry-run to install. It respects Git's configured hooks directory and refuses to replace an existing hook unless `--hook-force true` is supplied. Options also skip lint fixing or static tests. `ShowGitHooks` and `DisableGitHook` accept `--hook-type`; the defaults are all and `pre-commit`, respectively. The generated hook calls Make and requires the corresponding Anarchy components in the host build. SDK installation itself remains outside the build engine.

### NuGet packages

Implement `INuGetBuild` to pack projects under `src/`, including projects not yet in the solution (override `NuGetProjects` to select others). `Pack` compiles the solution and writes packages and symbols into a fresh `artifacts/packages/<run-id>/` directory; each project's MSBuild packaging settings determine its metadata, version, packability and symbol format. `Publish` runs `Pack` first, validates the whole batch and pushes packages sequentially, with every dependency in the batch before its consumers, including dependencies within the same layer and across target frameworks. Cycles, duplicate package IDs and incompatible in-batch dependency versions stop publication before the first push. Dependencies outside the batch must already exist on the feed. A failed push stops the rest; already pushed packages cannot be rolled back.

For example, `make publish SOURCE=https://api.nuget.org/v3/index.json` uses configured credentials, or supply `API_KEY` (prefer a secret environment variable in CI). Duplicate versions are skipped by default; set `--skip-duplicate false` on the build target to fail instead. `dotnet nuget push` handles matching `.snupkg` files alongside packages when the feed supports symbols. A successful push does not guarantee immediate availability on feeds with indexing delays.

To prepare a release locally, run `make release_bump RELEASE_PROJECT=Core.Events RELEASE_BUMP=minor` (also `major` or `patch`). It increments the selected project's own version and every transitive source-project dependent by the same kind of increment, once each, including test kits. It uses project references, not layer names, and does not commit or publish. Projects must have one explicit unconditional stable `major.minor.patch` version; prereleases and computed versions are not supported. Review and commit the resulting project files with the changes.

For overlapping roots needing different severities, supply one reviewed plan relative to a fixed baseline:

```sh
make release_bump RELEASE_PLAN='Automation=major,Testing.Runtime.Web=minor' RELEASE_BASE=origin/main
```

Each package receives the highest severity of the roots that reach it, calculated from its baseline version, not its current version. Already sufficient increases are preserved. An insufficient existing increase, a decrease, or inconsistent propagation stops the entire plan before it writes. The graph is the current project's references; all selected projects must have explicit stable versions. A project absent from the baseline stops the plan unless explicitly exempted. Publication status cannot be determined from Git: verify which affected packages are still at their initial, never-published version and list them with `RELEASE_EXEMPT='NewPackage,OtherPackage'` (an empty value means none). Exemptions must name affected projects with unchanged baseline versions, or new projects, and leave their versions unchanged; severity still propagates through them. Pass the same `RELEASE_EXEMPT` to `make validate_release` (`--ReleaseExempt` for `ValidateLocalRelease`): exempt projects then need no dependent bump, and an exemption naming an unknown project or one whose version differs from the baseline fails. Do not exempt a published package. Review all project files and any pre-existing increases before committing. `RELEASE_PLAN` cannot be combined with `RELEASE_PROJECT` or `RELEASE_BUMP`; `RELEASE_BASE` can also come from the saved `release.base` preference. Without a plan, the single-project command above keeps its original current-version increment behavior.

`make validate_release RELEASE_BASE=origin/main` compares current project versions with a Git commit or ref. For every existing package whose version increased, all existing transitive dependents must have at least the same severity bump (major > minor > patch); decreases fail. New projects have no baseline and are excluded from this comparison. Pass the same `RELEASE_EXEMPT` used to plan bumps. The PR workflow compares against the PR base commit. This checks propagation of version changes, **not** whether source changes themselves require a version bump.

#### Prepare releases before merging

Commit version bumps and release notes on the pull request branch before merging. If you already know the affected packages and bump severities, use the release plan above. For a change-based comparison, `release_bump_changed` defaults to patch bumps. Source-project changes propagate to all transitive package dependents, once each. Shared build settings affect all packages. Changes in tests, samples and build tooling do not normally cause a release; `Automation` is an exception for the root dotfiles it embeds, and its dependents follow. Central package version changes use restored dependency graphs, including transitive packages. Removal of a central pin, conditional entries, and changes to other central settings conservatively affect all packages because the previous restore graph is not available. Missing or invalid restored assets fail rather than silently missing consumers.

For a local comparison, check out the head commit with clean source/build settings and run:

```sh
make release_bump_changed RELEASE_BASE=origin/main RELEASE_HEAD=HEAD RELEASE_BUMP=patch
# or: make anarchy TARGET="GenerateReleaseFromChanges --release-base origin/main --release-head HEAD --release-bump minor"
```

The head defaults to `HEAD` and must match the checkout; arbitrary commit pairs can be compared by checking out the requested head first. Versions already increased relative to the baseline are retained, so a manual minor or major bump can be committed with a PR instead of receiving an additional patch bump. Existing version propagation rules are validated before writing. New packages are bumped from their declared initial version.

After bumping, run `make release_notes RELEASE_BASE=origin/main RELEASE_HEAD=HEAD` to fill missing `### <version>` entries in affected packages' `RELEASE-NOTES.md` files under `## Releases`. The baseline must be an ancestor of the checked-out head. The target uses commit subjects from that range, matched to affected projects and their transitive dependents using the current project graph. Merge commits are compared with their first parent; their subjects and those of commits on the merged branch may both appear. Existing entries are never overwritten, and missing release-notes files or Releases sections are created. Review generated notes before committing. A package with no attributable nonempty commit subject fails the target rather than generating an empty entry.

The GitHub workflow publishes versions already committed to `main`, in dependency order, and skips versions already on NuGet. See [GitHub package publishing](github-package-publishing.md) for permissions, trusted publishing setup, and manual retries.

### Source and test roots

Production code lives in `src` and tests in `tests` by default. Set `SourceRoot` or `TestsRoot` (relative to the root) in
`.fallout/parameters.json` (or pass `--source-root` / `--tests-root`), save `build.sourceRoot` / `build.testsRoot` in
`.anarchy-toolkit.json`, or override `IDefaultBuild.SourceDirectory` / `TestsDirectory` in `build/Build.cs`. For
the build, existing parameter resolution takes precedence over saved preferences, which take precedence over code
defaults and derived values. Packing, runnable apps, test-kit detection and the mock server's default expectations
folder follow these roots; layering has its own `layering.root` and defaults to `src`.

### Configuration and precedence

The build engine keeps its own state in `.fallout/`: the root marker, `parameters.json`, its generated `build.schema.json`
and `temp/`. Toolkit preferences are separate and optional in the solution-root `.anarchy-toolkit.json`; that file
always stays at the solution root.

For a build parameter, the engine's existing resolution (including command-line, environment and
`parameters.json`) wins first, followed by the matching saved preference, then the code's in-code or derived default.
This keeps every setting overridable at invocation time. The standalone CLI shares the file reader but does not
reference the build engine; its explicit arguments override saved preferences. Missing settings are never errors by themselves.
The full inventory, defaults and explicit editing commands are in [Automation Preferences](automation-preferences.md).

Preference editing is optional and explicit: Anarchy automation exposes `ShowAnarchyPreferences`, `SetAnarchyPreference
--PreferenceKey section.property --PreferenceValue '<JSON>'`, `UnsetAnarchyPreference --PreferenceKey
section.property`, and `ConfigureAnarchyPreferences`. The distributed Makefile wraps these as `make config_show`,
`make config_set KEY=section.property VALUE='<JSON>'`, `make config_unset KEY=section.property`, and
`make config_configure`. Editing validates the merged result before an atomic write and preserves unrelated settings;
normal target execution never writes preferences.

### How `IStandardBuild` finds test projects

`TestUnit`, `TestIntegration` and `TestEndToEnd` run the test projects of their kind. A project is of a kind when its name *is* the kind (a single `Unit` project) or when one of its dot-separated segments is the kind and another is `Tests`: `Tests.Unit.Core.Primitives`, `MyService.Unit.Tests` and `MyService.Tests.Unit` are all unit test projects. `TestKindAliases` (in `.fallout/parameters.json`, e.g. `["EndToEnd=Acceptance"]`) accepts other names for a kind; override `IsTestProjectOfKind` for another scheme. When `Compile` ran first, the tests skip restoring and building. `Pack` and `ContainerPublishAppArtifact` run `TestUnit` first, so delivery runs the unit tests and never the integration or end-to-end ones; see [Testing conventions](../conventions/testing.md#why-three-kinds-and-one-project-per-kind) for why.

Only projects that reference a test runner package themselves run: detection reads the project's own `PackageReference` items (those of its `Directory.Build.props` included) and looks for `xunit.v3`, `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` or `NUnit3TestAdapter`. Packages that arrive through a project reference, typically a shared `tests/Common`, do not count. The test projects the toolkit generates reference `xunit.v3`. Any other project of the kind under `TestsDirectory` is skipped with a warning that names it: reference the runner in it (for xUnit v3, `xunit.v3` and `<OutputType>Exe</OutputType>`), or set `<IsTestProject>false</IsTestProject>` if it holds no tests.

### Local `appsettings.Development.json`

`GenerateAppSettings` (`make appsettings` in this repo) writes the untracked `appsettings.Development.json` next to every tracked `appsettings.json.template` (override `AppSettingsTemplates` to choose which). The template holds only the keys a developer must override from the shared `appsettings.json`, and each value is a short explanation of what is expected and, optionally, where to find it:

```json
{
  "AuthService": {
    "Host": "Base URL of the identity service to develop against, ending with '/' (e.g. https://auth.dev.example.local/)",
    "ClientId": "OAuth client ID registered for the local application, as listed in the identity service's client registry"
  }
}
```

Each key not yet set is prompted for, showing its explanation; values already set and keys that are not in the template are kept, so re-run it whenever the template gains a key. A blank answer leaves the key out (an explanation is never written as a value) and it is reported as missing. `--reset-app-settings` (`RESET=true`) asks for every key again, offering the current value as default. Non-string template values are fixed defaults, copied when missing; keys named like a secret (`Password`, `Secret`, `Token`, `ApiKey`) are read with masked input. Without an interactive console (CI, redirected input) nothing is prompted and the missing keys are only reported. Keep `appsettings.Development.json` in `.gitignore`.

## Artifacts

`Artifacts` lists the deployable applications. A repository that only ships packages (like the toolkit) returns `[]`.

```csharp
public IReadOnlyCollection<Artifact> Artifacts => [
    new() { ProjectFile = this.As<IDefaultBuild>().SourceDirectory / "Apps" / "Apis" / "Users" / "Users.csproj" },
    new() { ProjectFile = this.As<IDefaultBuild>().SourceDirectory / "Apps" / "Jobs" / "ClientSync" / "ClientSync.csproj" },
];
```

## Test runners

Projects on [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro) (every `xunit.v3` project) run through the MSBuild `Test` target the platform injects; everything else (xUnit.net v2, [NUnit](https://nunit.org/)) runs through `dotnet test`. This is decided per project, so a solution can mix both. The reason: on the .NET 10 SDK, `dotnet test` uses the [VSTest](https://github.com/microsoft/vstest) target by default, which `xunit.v3` 4.x refuses to run under.

The two runners take different filter syntax, so each has its own property:

- `TestFilter`: a `dotnet test` expression such as `Category!=NoCI`, for the `dotnet test` projects.
- `TestingPlatformCommandLineArguments`: a platform command line passed through untouched, such as `--filter-not-trait Category=NoCI`, added to whatever the project sets in the MSBuild property of the same name.

Setting `TestFilter` while platform projects exist, without also setting `TestingPlatformCommandLineArguments`, fails the build and names the affected projects. Common translations:

| `TestFilter` | `TestingPlatformCommandLineArguments` |
|---|---|
| `Category!=NoCI` | `--filter-not-trait Category=NoCI` |
| `Category!=NoCI&Category!=Integration` | `--filter-not-trait Category=NoCI Category=Integration` |
| `Category=Unit\|Category=Integration` | `--filter-trait Category=Unit Category=Integration` |
| `Category=Unit&Speed!=Slow` | `--filter-trait Category=Unit --filter-not-trait Speed=Slow` |

### Test projects without tests

Microsoft.Testing.Platform fails a run in which no test ran, with [exit code 8](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-exit-codes). The test projects the toolkit generates start empty, so they ignore it in the build's test targets:

```xml
<Target Name="AllowNoTests" BeforeTargets="InvokeTestingPlatform">
  <PropertyGroup>
    <TestingPlatformCommandLineArguments>$(TestingPlatformCommandLineArguments) --ignore-exit-code 8</TestingPlatformCommandLineArguments>
  </PropertyGroup>
</Target>
```

It is a target because `dotnet run` passes a property of the project to xUnit's own runner, which rejects the option. `dotnet test` does not use it, and still fails while no project has tests.

Failing tests still fail the target. What also passes is a filter that selects nothing, and a project whose tests are not discovered. Remove the target from a project once it has tests, and check the number of tests the output reports after adding the first one.

## Customizing targets

Every target has a default implementation that a build can extend or replace. To add an ordering constraint while keeping the inherited dependencies:

```csharp
public Target Pack => d => d
    .Inherits<INuGetBuild>(b => b.Pack)
    .After<ILayeringBuild>(b => b.CheckLayering);
```

A component can also replace a target of a component it extends with an explicit implementation, which is how `IStandardBuild` narrows `IDefaultBuild.Test` to unit tests (`Target IDefaultBuild.Test => ...`).

## Extending the build from a package

The generated build host is `build/_build.csproj`, referencing `Anarchy.Toolkit.Automation.Build`, and `build/Build.cs`,
whose `Build` class derives from `AnarchyBuild` and lists the components `INuGetBuild`, `ILayeringBuild`,
`IDependencyMapBuild`, `IDependencyUpgradeBuild`, `IGitHooksBuild`, `IBoilerplateBuild`, `IDockerBuild`,
`IAgentSkillsBuild` and `IBuildTelemetry`. Its namespace is `<root namespace>.Build`. Next to them, `build/README.md`
(never overwritten) explains the project's role.

Installing the agent skills (`anarchy-toolkit skills install`, `make install_skills`, bootstrapping with agent skills,
or `SetupBoilerplate` with the `skills` item) also adds two root files when absent, and never replaces them:
`AGENTS.md`, which tells coding agents the role Anarchy Toolkit plays in the solution (packages and layers, where code
goes, the Makefile and build host, the skills in the first configured skill directory, the optional
`.anarchy-toolkit.json`, and which files the toolkit manages), and `README.md`, which links every project README under
`src/` and `tests/` plus `build/README.md`. Both belong to the solution afterwards; only the README's link list between
the `<!-- >>> anarchy-toolkit readmes` and `<!-- <<< anarchy-toolkit readmes` markers is regenerated, when scaffolding
adds projects or on demand with `make readme_map_sync` (`DRY_RUN=true` only shows the change), for example after adding
a project by hand. A README without those markers is left untouched.

The build host only runs the build, so it is listed in the solution but excluded from the solution build: no solution
configuration builds it (no `Build.0` entries in a `.sln`, `<Build Project="false" />` in a `.slnx`), and `Compile`,
the test targets and `Pack` never compile or pack it. Running any target (`make`, `scripts/build.anarchy.sh|ps1` or
`dotnet run --project build/_build.csproj`) compiles it on demand. `Lint` and `LintFix` still cover it with their single
solution-wide `dotnet format`, which loads every project the solution lists, built or not; `CheckLayering` ignores it as before. Solutions bootstrapped
or created by `SetupBoilerplate` get the exclusion; existing solutions keep their build project as it is. Keep
application and library code under the source root, and put custom build logic in `build/Build.*.cs` files.

A company can ship its own components and targets in a package: a `class AcmeBuild : AnarchyBuild` base with company
defaults, or interfaces such as `IAcmeDeployBuild : IContainerBuild` with extra targets. Reference the package from
`build/_build.csproj` and add the base type or interfaces to `Build`. A preset's `build` part does it at bootstrap:
`packages` become references, `baseType` replaces `AnarchyBuild` and `interfaces` (for example `IContainerBuild`) are
appended to the component list. See [Presets](automation-preferences.md#presets).

## Generating CLI tool wrappers

When `src/Automation.Build/specification/` contains tool specifications, the `GenerateTools` target writes wrappers to
`src/Automation.Build/Infrastructure/Service/Tool/<Tool>/*.Generated.cs`, one type per file. The target generates and
validates the replacement before moving the prior output. Keep hand-written sources outside that generated directory.
After changing a specification, run:

```bash
make anarchy TARGET=GenerateTools
```

See the build engine's documentation (linked above) for the specification format.
