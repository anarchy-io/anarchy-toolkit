# Agent instructions

{{SolutionName}} is built on [Anarchy Toolkit](https://anarchy-io.github.io/anarchy-toolkit/): its `Anarchy.Toolkit.*`
NuGet packages provide the architecture building blocks (modules, settings, telemetry, health checks, workers) and the
build, test and release automation. This file is yours: edit it to describe the solution itself.

## Start here

- The agent skills live in `{{SkillDirectory}}`. Load the `anarchy` skill first: it explains the solution layout, the
  rules and which `anarchy-*` skill covers building, testing, running, releasing or maintaining the solution.
- Run `make help` to list the make targets. They call the build host (`build/_build.csproj`), which also runs
  directly with `dotnet run --project build/_build.csproj -- <Target>` or `scripts/build.anarchy.sh` (`.ps1` on
  Windows).
- `README.md` maps the projects' own READMEs.

## Where code goes

- The toolkit's packages follow the layers `Core < Infrastructure < Bootstrap < Runtime < Automation`: a project only
  references lower layers.
- The solution's own projects follow the layering configured for it (the `layering` preferences in
  `.anarchy-toolkit.json`, folder mode under `src/` by default); `make check_layering` enforces it.
- Each scaffolded project's `README.md` says where it fits and what belongs in it.

## Preferences

The optional `.anarchy-toolkit.json` at the root holds the solution's toolkit preferences (layering, agent skill
directories, boilerplate items, ...). No preference file is required; command-line parameters override it.

## Toolkit-managed files

- Blocks between `# >>> anarchy-toolkit` and `# <<< anarchy-toolkit` markers (`Makefile`, `scripts/`, `.gitignore`,
  `.editorconfig`, `nuget.config`) are rewritten by `make boilerplate`: edit outside them.
- The command tables generated in the skills' `SKILL.md` files and the project map between the
  `<!-- >>> anarchy-toolkit` markers in `README.md` are regenerated: do not edit them by hand.
- Everything else (source, tests, this file, the README text outside the markers) belongs to the solution.

## Keeping the skills current

- `make skills_sync` refreshes the generated command tables after adding or changing make targets.
- `make skills_validate` checks the skills, as CI should.
