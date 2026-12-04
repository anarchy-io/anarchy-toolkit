# Agent instructions

Anarchy.Toolkit is a .NET developer platform built around three pillars (Architecture, Infrastructure and Build
Ecosystem), delivered from this .NET 10 monorepo as independently published NuGet packages (`src/`), with unit, integration and end-to-end tests
(`tests/Unit/`, `tests/Integration/`, `tests/EndToEnd/`), sample applications (`samples/`), an Anarchy build powered by Fallout (`build/`) and a documentation site (`docs/`).
@README.md has the overview.

## Rules

- Never stage, overwrite, move, revert or discard changes you did not make without asking: the working tree may hold
  the developer's own tracked, untracked or ignored work. Stage explicit paths or owned hunks, never all changes.
- Load `anarchy-contribute` for repository changes and before committing. @.github/CONTRIBUTING.md is authoritative
  contribution policy and explicitly permits a different agent execution order from the human order.
- For every multi-phase or multi-step plan, read @.agents/skills/anarchy-phase-workflow/SKILL.md directly and follow it
  by default alongside `anarchy-contribute`: this repository-local file defines the agent execution order, even if a
  same-name global skill is loaded. It is not distributed. Repository guidance never overrides higher-priority harness
  constraints or the user's authorized scope.
- Integrate the plan before the coordinator validates once. Select checks for the changes and their affected inputs:
  documentation-only work does not need build, formatting, layering, hierarchy or tests unless it affects them; skill
  changes require skill validation. Run `make lint_fix` for changed C# files, but skip it for non-C#-only work. Honor
  explicit plan and CI checks. Subagents do not run checks, formatting, commits or release commands. Safe provisional
  commits may precede validation so release notes can read history; do not hide failures or claim deferred checks passed.
- Coordinate one baseline-relative final version per package per pull request: the highest bump required by its own
  changes or dependency cascades, subject to initial-version exemptions. For multi-phase or multi-step plans, defer
  bumps until all planned implementation is integrated and the user explicitly confirms the final release plan; follow
  with release notes. Reuse adequate prior bumps, resolve overlapping roots and never inflate a major to simplify
  coordination. Follow CONTRIBUTING's supported-tooling limits; do not stack blind increments or hand-edit versions.
- Be critical about end-to-end tests for `Anarchy.Toolkit.Automation*`: spawning `dotnet` is expensive. Unit test
  business rules in process; reserve end-to-end tests for broad scenarios, extending existing ones first (see
  CONTRIBUTING).
- Once all owned changes are committed, write the pull request title and description, ready to paste, each in a
  fenced code block of raw Markdown following `.github/pull_request_template.md`; never include unrelated user work
  merely to make the worktree clean.
- Changing any public automation in-code default is a breaking change: require the appropriate major published-package
  version bump and dependent-package handling through the release tooling. Automation packages introduced or renamed
  on this branch remain at their initial `1.0.0`; document the breaking classification without bumping them.

## Skills

`.agents/skills` holds the skills for this repository:

- `anarchy`, `anarchy-adopt`, `anarchy-compose`, `anarchy-conventions`, `anarchy-develop`, `anarchy-environment`, `anarchy-release`,
  `anarchy-maintenance`: the toolkit's distributed skills, linked from `src/Automation/Boilerplate/.agents/skills`.
  Edit them there; they ship to users.
- `anarchy-conventions`, `anarchy-adopt` and `anarchy` copy pages from `docs/` into their `references/` (conventions,
  decisions, onboarding guides): edit the docs, then run `make skills_docs_sync` (CI checks it).
- `anarchy-contribute`: this repository's contribution, release, validation and commit rules.
- `anarchy-phase-workflow`: repository-only agent coordination and execution order; keep it here, never in the
  distributed boilerplate. Use the local file above rather than relying on a global skill installation.
- `anarchy-monorepo`: this repository's own make targets (CLI from source, documentation site, API reference).

Make targets name their skill with `#@`; `make skills_sync` owns their generated command tables and
`make skills_validate` (run in CI) checks them. Workflow-only skills need no generated table. Target discovery skips
Git-ignored `.mk` files (untracked, non-ignored ones still count), but ignored local skills inside configured skill
directories can still be discovered and pollute validation; running sync in that worktree can then contaminate
distributed command tables. Never modify, move, delete or stage those user files, or regenerate tables from unrelated
content to make validation pass. Report the local failure separately from any isolated clean-checkout result:
an isolated pass does not mean the original worktree passed.

## Where code goes

- @docs/portal/guides/architecture.md: the layers (`Core < Infrastructure < Bootstrap < Runtime < Automation`), project
  structure and DI modules. Projects only reference lower layers; `make check_layering` enforces it. Within a layer,
  this monorepo's packages also follow their name hierarchy (a package may reference its name ancestors, any lower
  layer, or a pair listed with its reason in `build/PackageHierarchy.cs`); `make check_package_hierarchy` (`IPackageHierarchyBuild`, from Automation.Build) enforces it
  for this repository only, never for solutions that use folder-mode layering.
- @docs/portal/guides/automation-builds.md: the `Automation.Build` components, targets and release process.
- @docs/portal/guides/automation-preferences.md: the optional root `.anarchy-toolkit.json`, settings inventory, precedence
  and explicit editing/saving flows. No preference file is required; layering defaults to folder mode under
  `src/Library` with standard application directories and layers, and the toolkit never guesses a mode.
- @docs/portal/packages/README.md: the package catalog; add new packages to it. Each package has its own `src/<Project>/README.md`
  linking to `RELEASE-NOTES.md`, whose `## Releases` entries are generated after the source commits exist. The copies
  under `docs/portal/packages/<Project>/` are generated and git-ignored.
- @samples/README.md: the sample applications; samples are not packed and are ignored by the layering check.
- The distributed Makefile, scripts and skills live in `src/Automation/Boilerplate/`; this repository's @Makefile
  includes them in place.

## Conventions

@docs/portal/contributing/README.md: the rules for this repository. Every convention below is required here (the
"Opting out" sections only apply to adopters):

- @docs/portal/conventions/layering.md
- @docs/portal/conventions/code-organization.md
- @docs/portal/conventions/naming.md
- @docs/portal/conventions/usecases-and-aggregates.md
- @docs/portal/conventions/dependency-injection.md
- @docs/portal/conventions/async.md
- @docs/portal/conventions/exceptions.md
- @docs/portal/conventions/enums.md
- @docs/portal/conventions/observability.md
- @docs/portal/conventions/endpoints.md
- @docs/portal/conventions/testing.md

Feature guides: @docs/portal/guides/observability.md, @docs/portal/guides/building-uis.md, @docs/portal/guides/database-providers.md,
@docs/portal/guides/mock-server.md. @docs/portal/guides/README.md summarises each guide; @docs/portal/decisions/README.md lists the values
and ADRs.

## Practical notes

- The build that matters is Release with warnings as errors:
  `dotnet build Anarchy.Toolkit.sln -c Release -p:TreatWarningsAsErrors=true`. Analyzer findings (e.g. xUnit1051: pass
  `TestContext.Current.CancellationToken` to calls that accept a token) only show up there.
- Unit tests run on Microsoft.Testing.Platform: `cd tests/Unit && dotnet run -c Release --no-build -- -class "*MyTest"`
  (or `-namespace "…"`). Their folders mirror the `src/` projects.
- Package versions are centrally managed in @Directory.Packages.props; respect the compatibility notes in it.
- Build targets that need the build's runnable projects only consider `Exe` projects under `src/`.
