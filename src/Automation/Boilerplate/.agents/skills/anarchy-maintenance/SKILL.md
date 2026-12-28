---
name: anarchy-maintenance
description: "Maintaining an Anarchy Toolkit solution's tooling: upgrade NuGet dependencies, manage Git hooks, run any Anarchy build target or list them, install boilerplate files, generate the API reference, and install, sync and validate agent skills, including writing skills for the solution's own make targets. Use it for upgrades, hooks, build targets without a dedicated make target, or skill upkeep."
---

# Maintain the tooling

## When to use

- Upgrading packages or the toolkit itself.
- Installing or removing Git hooks.
- Running an Anarchy target that has no make target.
- Adding make targets, or keeping the agent skills in step with them.

## Workflows

**Update dependencies**: `make upgrade_dependencies` lists outdated packages with the embedded
[dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated) library (no global tool);
with the user's agreement, add `UPGRADE=true`. Respect the compatibility notes in `Directory.Packages.props`, then run
`make test_unit` (it compiles first). Without the flags it prompts, which fails in non-interactive shells.

**Renamed toolkit packages**: old IDs get no new releases (`Configuration` → `Bootstrap`, `Hosting` → `Runtime`,
`Hosting.Workers` → `Runtime.Workers`, `Web*` → `Runtime.Web*`, `Testing.Web` → `Testing.Runtime.Web`,
`Infrastructure.Persistence.{Mysql,Oracle,Postgres}` → `Infrastructure.Persistence.Db.*`, `Testing.{Mysql,Oracle,Postgres}`
→ `Testing.Db.*`, `Core.Observability` → `Core.Telemetry`, `Build.Cli` → `Automation`, `Build.Fallout`/`Build.Nuke` →
`Automation.Build`, `Build.Cli.Tool` → `Automation.Build.Cli`; all prefixed `Anarchy.Toolkit.`). To switch, change the
IDs in `Directory.Packages.props` and the project files, update `using` directives to the new namespaces, build, then
`make dependency_map`.

**Git hooks**: `make git_hooks_enable OPTIONS="--dry-run"` previews the pre-commit hook (lint fix and tests); run it
without `--dry-run` once the user agrees. `--force` replaces an existing hook: ask first.

**Build targets**: every operation has a make target; for anything else, `make anarchy_help` lists the build targets
and parameters, and `make anarchy TARGET="<Target> --<Parameter> <value>"` runs one. To run several, list them in a
single call (`make anarchy TARGET="Lint CheckLayering"` or `dotnet run --project build/_build.csproj -- Lint CheckLayering`)
so their shared `Restore`/`Compile` run once. `TARGET` is parsed as a shell-style argument list (quotes group spaces).
The parser treats shell substitutions and expansions as text. Makefile-defined wrapper options can reference other
Make variables; command-line and environment options are forwarded literally. Named wrappers select their own build
target even when a parent Make invocation supplies `TARGET`.

**Boilerplate**: `make boilerplate ITEMS=Makefile,scripts APPEND=true` installs packaged files into the solution. It
never overwrites: on a conflict it writes nothing and lists the files. Look before writing:

- `make boilerplate_diff ITEMS=Makefile,scripts` (or `anarchy-toolkit boilerplate diff Makefile scripts`) prints a
  unified diff from the solution's copies to the packaged ones; `anarchy-toolkit boilerplate list` and
  `boilerplate show <path>` read the packaged files without installing anything.
- `make boilerplate ... DRY_RUN=true` reports what an install would create, keep, update or refuse.
- `.gitignore` and `.editorconfig` hold the toolkit's settings in a managed block (`# >>> anarchy-toolkit` ...
  `# <<< anarchy-toolkit`): never edit inside it; put the solution's own entries below it (in `.editorconfig`, repeat the
  section, such as `[*.cs]`, and set the override there: later entries win). `APPEND=true` replaces
  only that block, and warns about tracked files the new `.gitignore` ignores: ask the user whether to untrack them
  or add a `!` exception.
- `.gitattributes` has a managed block first too. The `Makefile`, `scripts/make/**/*.mk`, every script under `scripts/`
  (`*.sh`, `*.ps1`, `*.env`; the shebang stays above the block), `nuget.config` and `SonarLint.xml` (XML comments inside
  the root element) have a managed block too:
  `APPEND=true` replaces only the block of a copy that has one, and `boilerplate diff` shows only the block's
  changes. Put the solution's own targets, script lines and package sources outside the block. A changed copy
  without the markers is still a conflict.

A preset can ship make targets: `.mk` files in `scripts/make/extra/` are included by the Makefile and listed by `make help`
after the distributed ones, with no edit to the Makefile (existing solutions receive the include line through
`make boilerplate_sync`).

To pick up a newer Makefile or scripts, preview with `make boilerplate_sync DRY_RUN=true` (or
`anarchy-toolkit upgrade --skip-packages --dry-run`), then, with the user's agreement, `make boilerplate_sync`: it
rewrites only the content between the markers and adds missing packaged files, except the paths listed in the
`boilerplate.preserve` preference of `.anarchy-toolkit.json` and missing files that only preserved files use (replacing
`scripts/console/banner.sh` leaves out its `banner-compact.sh` and `banner-wide.sh` variants). For files without markers, diff them and
propose the changes to the user.

After adding a project (or its `README.md`) by hand, run `make readme_map_sync` to list it in the root `README.md`;
`DRY_RUN=true` previews the change. Only the block between the `anarchy-toolkit readmes` markers is rewritten.

**Upgrade Anarchy itself**: `anarchy-toolkit upgrade` lists newer `Anarchy.Toolkit.*` packages (found with the embedded
[dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated) library), lets the user pick which to upgrade and
offers to re-synchronize the boilerplate. `--dry-run` only reports; `--yes` applies everything without prompting, so
use it only with the user's agreement. Then run `make compile` and the tests, and read the packages' release notes.

**Presets**: a solution bootstrapped with a preset lists it in the top-level `presets` of `.anarchy-toolkit.json`;
`scaffold` reapplies its modules, host-builder lines and packages to new applications. Install a preset's skills
later with `anarchy-toolkit skills install --preset <reference>`. A preset file listed with `"overwrite": true` replaces
the packaged copy at bootstrap, and `make boilerplate_sync` / `anarchy-toolkit upgrade` then keep the preset's copy; files
in `boilerplate.preserve` are left as the solution has them; a preset cannot append outside a managed block, so extra
content ships as a separate file the solution includes. This only holds while the saved preset still resolves: run
`anarchy-toolkit config show` before syncing, and if the preset is unresolvable, expect the packaged file to be rewritten
(or the overwrite to be skipped) until the reference resolves or the file is preserved.

**Agent skills**: skills live in `.agents/skills/<name>/SKILL.md`. A `#@ <skill>` comment ties make targets to a skill:
at the top of a `.mk` file for all its documented (`#?`) targets, or right below one target for just that one (`#@ -`
exempts it; a bare `#@` means `<solution-prefix>-<file>`). Every `.mk` file under the solution is read, except build
outputs, dependencies and files Git ignores; untracked files that are not ignored are read too.
1. When adding a make target, document it with `#?` (and `#+ VAR|type|description` for its variables) and mark it.
2. `make skills_sync` creates missing skills from a template and rewrites only the block between the
   `anarchy:commands` markers. Everything else in a skill is free text: replace the template's TODOs with when to use
   the commands and how to combine them, as this skill does.
3. `make skills_validate` (run in CI) fails on missing skills, placeholder descriptions, missing `## When to use` or
   `## Commands` sections, or outdated commands.

`make install_skills` (or `anarchy-toolkit skills install`) installs the toolkit's skills; existing files are kept. It also
adds a root `AGENTS.md` (the toolkit's role, layers, build host, skills and managed files, for coding agents) and a
root `README.md` mapping the project READMEs, each only when absent; both then belong to the solution. Only the README's
map between the `<!-- >>> anarchy-toolkit readmes` markers is regenerated, when scaffolding adds projects; a README
without the markers is never touched.

**Write a skill for your own Make targets**: add `#?` descriptions (and `#+ NAME|type|description` for parameters) to
each documented target. Put `#@ <skill-name>` at the top of a `.mk` file to assign all its documented targets, or
immediately below one target to assign just that target; use `#@ -` to exclude it. Then run `make skills_sync`, replace
the generated skill's TODO text with the workflow and cautions, and run `make skills_validate`.

## Commands

<!-- anarchy:commands:begin (generated by 'make skills_sync' from the Makefiles' #? comments) -->
| Command | What it does | Parameters |
|---|---|---|
| `make install_skills` | Installs the toolkit's agent skills into .agents/skills (existing files are kept) |  |
| `make skills_validate` | Checks that the agent skills required by #@ markers exist and list the current make targets | `PREFIX` (str): Prefix of skills named by a bare #@ (DEFAULT=the solution's name) |
| `make skills_sync` | Creates missing agent skills and refreshes their generated commands from the make targets | `PREFIX` (str): Prefix of skills named by a bare #@ (DEFAULT=the solution's name) |
| `make api_reference` | Generates the DocFX API reference website from the compiled packages (needs IApiReferenceBuild) |  |
| `make anarchy` | Runs any target via the build project | `TARGET` (str): Build target and parameters, parsed as a shell-style argument list without command substitution<br>`ENV` (str): Set to "ci" to run it as a CI build (--IsCiBuild true)<br>`ANARCHY_RELOAD_ENV` (bool): Reload the shell environment before running the build (default=true)<br>`ANARCHY_LOG_LEVEL` (str): Build log level (default=Information) |
| `make anarchy_help` | Prints the build project's help information | `ANARCHY_RELOAD_ENV` (bool): Reload the shell environment before running the build (default=true)<br>`ANARCHY_LOG_LEVEL` (str): Build log level (default=Information) |
| `make upgrade_dependencies` | Allows for upgrading all solution dependencies at once (powered by dotnet-outdated, https://github.com/dotnet-outdated/dotnet-outdated) | `LOCK` (str): Specifies whether package versions should be partially locked. Possible values: "Major" (default), "Minor" or "None".<br>`UPGRADE` (bool): Allow upgrading without prompting (DEFAULT=false) |
| `make git_get_head_sha` | Gets the current HEAD SHA of the Git repository |  |
| `make git_hooks_enable` | Sets up a GIT hook | `OPTIONS` (str): Set to "--help" for options, including --no-skip-* overrides for saved hook preferences |
| `make config_show` | Shows saved Anarchy preferences separately from effective defaults |  |
| `make config_set` | Saves one typed JSON preference override | `KEY` (str): Preference path, e.g. docker.waitForHealthy (required)<br>`VALUE` (str): JSON value, e.g. false, ["db"], or "a string" (required) |
| `make config_unset` | Removes one saved Anarchy preference override | `KEY` (str): Preference path, e.g. docker.waitForHealthy (required) |
| `make config_configure` | Interactively edits optional Anarchy preference overrides |  |
| `make git_hooks_disable` | Removes a configured Git Hook | `HOOK_TYPE` (str): Name of the hook (default: pre-commit) |
| `make git_hooks_show` | Shows content of a configured Git Hook | `HOOK_TYPE` (str): Name of the hook (default: all) |
| `make boilerplate` | Installs selected boilerplate items (Makefile, scripts, settings files...) without overwriting files | `ITEMS` (str): Comma-separated items, e.g. Makefile,scripts (DEFAULT=all but the agent skills)<br>`EXCLUDE` (str): Comma-separated items to leave out<br>`APPEND` (bool): Sync the managed block of existing settings files, Makefile, make targets, scripts and nuget.config (DEFAULT=false)<br>`DRY_RUN` (bool): Only report what would be created, kept, updated or conflict (DEFAULT=false) |
| `make boilerplate_diff` | Shows how the solution's boilerplate files differ from the packaged ones, without writing | `ITEMS` (str): Comma-separated packaged paths or folders, e.g. Makefile,scripts (DEFAULT=all but the agent skills) |
| `make boilerplate_sync` | Adopts the newest packaged boilerplate: rewrites the anarchy-toolkit blocks and adds missing files | `ITEMS` (str): Comma-separated packaged paths or folders, e.g. Makefile,scripts (DEFAULT=all but the agent skills)<br>`DRY_RUN` (bool): Only show the planned changes and their diffs (DEFAULT=false) |
| `make readme_map_sync` | Regenerates the project map between the anarchy-toolkit markers of the root README.md | `DRY_RUN` (bool): Only show whether the map would change, and its diff (DEFAULT=false) |
<!-- anarchy:commands:end -->
