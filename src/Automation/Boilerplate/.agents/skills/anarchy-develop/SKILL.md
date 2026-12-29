---
name: anarchy-develop
description: "Day-to-day development in an Anarchy Toolkit solution: set up the environment and SDK, restore, compile, run applications, generate local appsettings, lint, run unit, integration and end-to-end tests, check the layered architecture, refresh the dependency map and run the pull request checks. Use it for any build, run or test task."
---

# Develop an Anarchy solution

## When to use

- Setting up a freshly cloned or bootstrapped solution.
- Checking a change before committing it, or reproducing the pull request checks.
- Running one or more applications locally.

## Workflows

**First setup**: `make install` (SDK, restore, compile; `ENV=ci` skips the SDK step), then `make appsettings` if the
applications have `appsettings.json.template` files. It prompts for each value: run it in an interactive terminal or
ask the user for the values. Never commit `appsettings.Development.json`.

**Chaining targets (keep runs short)**: every make target that wraps a build target first builds `build/_build.csproj`,
then runs that target with its dependencies, usually `Restore` and often `Compile`. `make test_unit lint check_layering`
therefore repeats all of that three times, and so does the output you read. To run several checks:
- Prefer an existing combined target: `make pull_request` (lint, layering, all tests) or `make test` (all tests).
- Otherwise run the build targets in one call, so shared dependencies run once:
  `dotnet run --project build/_build.csproj -- Lint CheckLayering TestUnit`. Target names are the PascalCase ones in
  `make anarchy_help` (`make check_layering` is `CheckLayering`, `make dependency_map` is `GenerateDependencyMap`).
- Already compiled and nothing changed since? Add `--skip Restore Compile` to skip those dependencies (`--skip` with no
  names skips every dependency). Do not skip after editing code.
- Use single make targets for one-off runs, and run a test project directly for a subset (see **Tests**).

**Before committing**: `dotnet run --project build/_build.csproj -- Lint CheckLayering TestUnit` (one restore and compile
for all three), or `make pull_request` when the other test kinds can run too.
- `lint` fails on formatting; `make lint_fix` rewrites the files, then review the diff.
- `check_layering` fails when a project, file import or folder points to a higher layer. Move the code down a layer or
  invert the dependency; never reference a higher layer. If the layering itself looks wrong, ask the user.
- **Layering configuration**: before adding a project, scaffolding or judging architecture, read any `layering`
  overrides in `.anarchy-toolkit.json`. `mode` is `folder` (the layer is the project's application folder, else its
  first folder under `libraryRoot`) or `prefix` (the name up to the first dot); with no override, folder mode uses
  `src/Library`, the `src/Apps/{Apis,Jobs,Ui}` application folders and `Core < Infrastructure < Bootstrap < Runtime < Apps`.
  Place projects so the effective mode finds their layer and never mix modes. Missing settings are valid; pass
  operation arguments or explicitly save preferences instead of inferring the layout. Use `anarchy-toolkit config`
  or the `config_show`, `config_set`, `config_unset`, `config_configure` Make wrappers for deliberate preference
  editing. Build CLI/environment/parameter resolution takes precedence over saved overrides, then code defaults.
- Analyzer warnings are errors in Release builds; fix them instead of suppressing them.
- When projects, references or packages changed, add `GenerateDependencyMap` to the same call and commit
  `docs/dependency-map.html`.

**Tests**: unit tests need nothing else. If the build opts into `ITestEnvironmentBuild`, integration and end-to-end
targets start the Compose environment and wait for configured readiness; otherwise start required local services with
`make start` (see `anarchy-environment`). `make test_integration_mocked` also manages the mock server. Tests that assert
telemetry use `FixtureTelemetry` from `TestCaseBase` (an in-memory `AppTelemetry`). For a subset, run the test project
directly, e.g. `dotnet run --project tests/Unit -c Release -- -class "*OrderTest"`. `COMPILE=true` rebuilds first.
To connect an existing test suite to a source project and create its mirror folder, use
`anarchy-toolkit scaffold tests unit --for src/<project>/<project>.csproj`; the test and common projects must already exist.
For web applications, derive from `DependencyInjectionTestCaseBase<TEntryPoint>` in `Testing.Runtime.Web` and pass
`validateDependencyInjection: true` to opt into scope and build validation in a test.

**Test kinds**: the build finds tests by kind (`Unit`, `Integration`, `EndToEnd`) from project names such as
`tests/Unit/Unit.csproj` or `Shop.Tests.Unit`. Keep one project per kind: projects do not run in parallel with each
other, while tests inside one do. Unit tests must not need external resources: packing and container publishing run
them, and never the other kinds. A repository with other names (e.g. `*.Tests.Acceptance`) maps them with
`"TestKindAliases": ["EndToEnd=Acceptance"]` in `.fallout/parameters.json` instead of renaming; another scheme means
overriding `IsTestProjectOfKind` in `build/Build.cs` (ask the user first).
A test project added or moved by hand must declare the test runner itself, as the scaffolded ones do: a `PackageReference`
to `xunit.v3` and `<OutputType>Exe</OutputType>`. A runner that only arrives through the common test project is not
detected, and the project is skipped with a warning. After adding the first test of a project, check that the output
reports it ran: a green target alone does not show it, because scaffolded projects pass with no tests. Then
remove the `AllowNoTests` target from the project.

**Run applications**: in a single-app solution, `make run_app` runs the application (its generated
`scripts/make/targets/application.mk` is yours to edit). In a
monorepo, `make list_projects` shows the names; `make anarchy_run_app PROJECT_NAME=<name>`,
`make run_app PROJECT_PATH=src/<Path>/<Name>.csproj` or `make run_apps PROJECT_NAMES=Api,Ui`. They run in the
foreground until stopped: start them in the background or a separate
terminal if you need to keep working, and stop them when done.

**Pull request**: `make pull_request` (add `ENV=ci` to match CI exactly) runs lint, the layering check and all tests.

**Windows without Make**: supported build targets can run directly with
`./scripts/build.anarchy.ps1 <Target> [--parameter value]` (PowerShell launcher, same defaults as
`build.anarchy.sh`) or `dotnet run --project build/_build.csproj -- <Target> [--parameter value]`. `Compile`, test targets, `Lint`,
`CheckLayering` and `Pack` do not require Bash. Make workflows, SDK bootstrap scripts and generated Git hooks still
need Make and Bash; see [Without Make](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-builds.html#without-make-including-windows).

**Something odd**: `make info` prints the environment; `make clean` or `make rebuild` start over.

## Commands

<!-- anarchy:commands:begin (generated by 'make skills_sync' from the Makefiles' #? comments) -->
| Command | What it does | Parameters |
|---|---|---|
| `make anarchy_run_app` | Runs one of the solution applications via the Build project | `PROJECT_NAME` (str): Name of the application to run |
| `make run_app` | Runs one of the solution applications in the CLI | `PROJECT_PATH` (str): Path to the application's project |
| `make run_apps` | Runs multiple runnable (OutputType=Exe) projects under src/ in parallel | `PROJECT_NAMES` (str): Comma-separated names of the applications to run |
| `make lint` | Runs linter analysis on the whole solution |  |
| `make lint_fix` | Runs the linter auto-fixer on the whole solution | `AUTO_STAGE` (bool): Restages files during pre-commit |
| `make pull_request` | Runs all tests and validations for the Pull Request CI-pipeline |  |
| `make test` | Runs all solution tests |  |
| `make test_unit` | Runs unit tests | `COMPILE` (bool): Rebuilds the solution before running tests (DEFAULT=false) |
| `make test_integration` | Runs integration tests, preparing local services if the build opts in | `COMPILE` (bool): Rebuilds the solution before running tests (DEFAULT=false) |
| `make test_end_to_end` | Runs end-to-end tests | `COMPILE` (bool): Rebuilds the solution before running tests (DEFAULT=false) |
| `make check_layering` | Verifies the layered architecture: references, imports, layer folders |  |
| `make dependency_map` | Generates docs/dependency-map.html: project references, layers and where the code lives |  |
| `make info` | Prints out host-relevant information |  |
| `make install` | Sets up the development environment, restores dependencies and compiles | `ENV` (str): Defaults to "dev"; "ci" skips local environment setup<br>`WITH_HOOKS` (bool): Enable local GIT hooks (DEFAULT=false) |
| `make install_dev_env` | Installs the SDK and configures the local development environment |  |
| `make install_sdk` | Installs or validates the .NET SDK required by global.json |  |
| `make install_dependencies` or `make restore` | Installs the dependency packages |  |
| `make rebuild` | Cleans and reinstalls the local development environment |  |
| `make check_package_hierarchy` | Verifies the package hierarchy: same-layer references only to name ancestors or allowed pairs (needs IPackageHierarchyBuild) |  |
| `make clean` | Cleans build outputs across the solution |  |
| `make build` | Cleans and builds the full solution |  |
| `make compile` | Compiles the solution |  |
| `make list_projects` | Lists all projects within the solution |  |
| `make appsettings` | Generates the untracked appsettings.Development.json files from their appsettings.json.template | `RESET` (bool): Ask again for every template key, offering the current value as default (DEFAULT=false) |
<!-- anarchy:commands:end -->
