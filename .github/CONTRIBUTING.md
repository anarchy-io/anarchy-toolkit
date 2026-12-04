# Contributing

Thank you for contributing! For a bug report, include the expected and actual behavior, a minimal reproduction, and your .NET SDK and operating system versions. For larger changes, open an issue first to discuss the approach.

## Getting started

Install the .NET 10 SDK (see `global.json` for the minimum version and roll-forward policy), Git, and Make. Clone the repository and build the solution:

```bash
dotnet build Anarchy.Toolkit.sln -c Release -p:TreatWarningsAsErrors=true
```

Run `make help` for every target, with its parameters. Dependencies restore from nuget.org. See the [README](../README.md) for the Make and Anarchy commands. The [conventions](../docs/portal/conventions/README.md) are recommendations for applications built on the platform, but rules for contributions to this repository: [Contributing Conventions](../docs/portal/contributing/README.md) lists them with the rules that only apply here. Choices that shape the packages are recorded in [Values and Decisions](../docs/portal/decisions/README.md).

## Making a change

1. Create a branch from `main` and keep changes focused; never make contribution commits directly on `main`.
2. Follow the existing architecture and conventions. Add or update tests and documentation for changed behavior.
3. Plan package versions for the whole branch, including transitive dependents, using [the release rules below](#publishing-packages-maintainers). Repository-only guidance changes do not need package bumps.
4. Run the required [validation](#validation-and-generated-files), review the diff, and make focused commits. Release notes are generated **after** the implementation and versions have been committed; review and fold them into those commits, then validate the release against the same base.
5. Open a pull request describing the change, why it is needed, and how it was tested. Link related issues and respond to review feedback.

This is the default human order. Coding agents use the explicit [agent order](#working-with-coding-agents) instead: they may defer checks and make provisional local commits before validation. Both orders require the same final quality, release and history gates. A provisional commit is not evidence that checks passed.

NuGet dependencies are centrally managed in `Directory.Packages.props`. Review compatibility constraints in that file when updating packages; Dependabot proposes weekly grouped updates for NuGet and GitHub Actions.

## Validation and generated files

Run Release with warnings as errors, ensure all code is correctly formatted, and check layering, package hierarchy and unit tests. Run integration, end-to-end and other checks relevant to the change or required by the active plan and CI. Unit tests use xUnit v3 and Microsoft.Testing.Platform: `tests/Unit/` mirrors the `src/` projects; tests driving real tools live in `tests/Integration/`, and tests of user-facing entry points in `tests/EndToEnd/`.

Be critical before adding end-to-end coverage for `Anarchy.Toolkit.Automation*`. Every test that spawns `dotnet` (building or running a generated solution, the build host or the CLI as a process) costs tens of seconds, and compiling repository projects is serialized by `RepositoryBuildLock`. Test business rules, plans, rendered templates, generated files, option parsing and validation with unit tests (`ToolkitSolutionFixture`, `ScriptedPrompter`, fakes), calling the CLI in process. Reserve end-to-end tests for broad scenarios that only a real process proves: a generated solution builds, a host starts and answers, a Make target reaches the build. Extend an existing end-to-end scenario before adding one, never add a case to cover a single rule or option, and state in the pull request why new end-to-end coverage is needed and what it costs.

For integrated agent work, start final validation with **`make lint_fix` directly**, rather than waiting for lint to fail. Inspect the worktree first: the formatter operates across the solution and must not rewrite unrelated user work. If that cannot be guaranteed, use a clean isolated worktree containing only the intended commits, or ask before proceeding. Review its output and diff, address any files or diagnostics it could not fix automatically, and rerun the affected formatting check when necessary. Stage only owned changes. A successful `lint_fix` covering the final inputs with no unresolved formatting issues satisfies the local formatting gate; do not run `make lint` or `Lint` again merely to duplicate it. Any independently required CI check still applies.

Then use one build invocation for the common validation targets, sharing their restore/compile prerequisites:

```bash
dotnet run --project build/_build.csproj -- CheckLayering CheckPackageHierarchy TestUnit --Configuration Release --TreatWarningsAsErrors true
```

`Compile`, reached through `TestUnit`, builds the solution in Release with warnings as errors, equivalent to the standalone build above; do not run both merely to repeat the same compilation. Append relevant targets such as `TestIntegration`, `TestEndToEnd`, `ValidateAgentSkills` and `ValidateLocalRelease` to the same invocation where applicable. Supply `--ReleaseBase <base-commit>` for release validation. Run each required gate once on the integrated final inputs, not once per package, item or commit. Keep a concise result summary and full failure diagnostics; never hide an exit status. CI's required checks remain mandatory.

When a check fails, fix the cause and rerun the failing and affected checks, not the whole suite mechanically. `--skip Restore Compile` is only for a rerun with unchanged restore/build inputs and valid existing outputs; it is not permission to test stale binaries after source, project or generated-code changes. A focused unit rerun is `cd tests/Unit && dotnet run -c Release --no-build -- -class "*MyTest"` under the same condition. Changes after validation invalidate affected results. A history-only rewrite preserving the final tree does not invalidate build results.

Keep generated artifacts with their inputs:

- When projects, project references or package dependencies change, generate and commit `docs/portal/dependency-map.html` (`GenerateDependencyMap`, or `make dependency_map`). Check package hierarchy for same-layer references; any exception needs its reason in `build/PackageHierarchy.cs`. This hierarchy is monorepo-only, not an adopter requirement.
- When Fallout parameters or targets change, include the regenerated `.fallout/build.schema.json`.
- Make targets identify their owning skill with `#@`. Update that skill's hand-written guidance, then run `make skills_sync` and validate with `ValidateAgentSkills` in the final batch (or `make skills_validate`). Generated command tables are generator-owned; do not hand-edit them. Distributed targets use `src/Automation/Boilerplate/.agents/skills`; repository-only targets use the appropriate repository-local skill. Adding or changing skills alone also requires skill validation, but not command-table synchronization when command coverage is unchanged. Every skill needs a unique lowercase-letter/digit/single-hyphen name matching its directory (up to 64 characters) and a nonempty description (up to 1024 characters). A workflow-only skill with no owning targets needs no generated commands table.
- Changes to copied conventions, decisions or bundled guides require `make skills_docs_sync`; review and commit the relevant generated references. Run generators after integration and before the final checks that consume their output, not once per task.

`skills_validate` target discovery skips Git-ignored `.mk` files (untracked, non-ignored ones still count), but ignored skill files inside configured skill directories can still be discovered. Unrelated skills can pollute validation, and running `skills_sync` in that worktree can then contaminate distributed command tables. Report the discovered paths and local failure; never rename, move, delete, rewrite or stage those user files, change ignores, reduce validation coverage or regenerate tables to include unrelated targets as a way to make the check green. A clean isolated checkout of the intended commits can distinguish a repository failure from local contamination. Report that isolated result separately: an isolated pass does not mean the original worktree passed.

## Working with coding agents

Agents follow [`AGENTS.md`](../AGENTS.md) and the repository-local [`anarchy-contribute`](../.agents/skills/anarchy-contribute/SKILL.md). For every multi-phase or multi-step plan, they must also read and follow the repository-local [`anarchy-phase-workflow`](../.agents/skills/anarchy-phase-workflow/SKILL.md) by default, even when a same-name global skill exists. This guide sets the shared final contribution requirements; the local phase skill specifies an agent execution order designed to limit context and avoid duplicated validation, not an exception to those requirements. None overrides higher-priority harness constraints, the user's authorized scope or a prohibition on checks/commits. The phase workflow ships only in this repository, not in the distributed boilerplate.

The coordinating agent uses this order:

1. Inspect the initial worktree, index, branch, history and versions. Before any commit, create a branch from `main` if not already on an appropriate work branch; never commit directly on `main`. Record the fixed base commit (normally the merge base with `main`), the task scope, owned files, existing user changes and required checks. Never stage, overwrite, move, revert or discard work it did not make without permission. Use explicit paths, or owned hunks when a file contains mixed changes; never `git add -A` or `git commit -a`.
2. Delegate independent tasks with non-overlapping file ownership where permitted and supported; integrate dependent tasks sequentially. Prefer the configured GitHub Copilot provider when available and permitted, allowing its automatic model selection when the harness has no override. Never require an unsupported model parameter, invent an ID or silently switch providers. Work serially or ask if a required provider is unavailable.
3. Subagents implement only their assigned work and report changed files, risks, semantic impact and proposed tests. They do **not** run checks, formatting, commits, release commands or package bumps. The coordinator owns integration, shared generated/release files and final validation.
4. Integrate each phase, tests and documentation; collect package impacts in one release ledger across the whole plan. Resolve overlapping cascades and perform required generation when its inputs are ready. For a multi-phase or multi-step plan, do not bump versions at the end of individual phases: wait until all planned implementation is integrated, present the final baseline-relative release plan and obtain the user's explicit confirmation before applying any bump. If confirmation is unavailable or refused, stop before bumping and report the remaining release and validation work. If a release command requires a clean committed head, make focused provisional commits of owned work, or use an isolated clean worktree; never stash, commit or discard user work to satisfy it.
5. At the end of a multi-phase or multi-step plan, after the user's confirmation, apply the agreed release plan. Commit implementation and versions provisionally with the required scopes and boundaries, then generate release notes from those commits as the next release step; review the complete entries and fold them into their owning commits. Do not generate notes from uncommitted implementation or expect an existing version entry to refresh itself. Skip bumping and notes when no package release is needed.
6. Run `make lint_fix` safely, review its diff, then run the single integrated validation batch and applicable release checks. Defer these checks until the phase is integrated rather than repeating them after each item or commit. Fix failures and rerun only invalidated checks with their needed prerequisites.
7. Fold owned formatting, analyzer and review fixes into their originating branch commits. Preserve user changes and avoid rewriting others' commits. Verify the final history is atomic, dependency-ordered and individually compilable as described below, and verify the final tree; then provide a ready-to-paste PR title and description with the actual check outcomes. Do not push, publish or open the PR unless asked.

The one-pass rule is about avoiding redundant successful runs, not skipping necessary checks or suppressing failures. Do not disable hooks, analyzers, tests, release checks or CI, add exclusions to conceal failures, or claim a deferred check passed. When the user requests implementation only, stop before forbidden checks or commits and clearly report what remains. You remain responsible for reviewing the agent's changes and history.

## Branches and commit messages

Use scoped conventional commit titles: `type(scope): Description`, starting the description with an uppercase letter. Types include `feat`, `fix`, `docs`, `test`, `build`, `ci`, `chore`, `refactor` and `revert`; use `!` before the colon for a breaking change. Choose a scope identifying the affected project or area. For example:

```text
feat(Automation.Build): Add configurable solution boilerplate
docs(contributing): Document commit conventions
chore(release): Bump affected packages
```

Keep titles plain text. Apostrophes around names of existing classes, objects or files are the only permitted formatting; do not use Markdown backticks or emphasis. A body follows an empty line, may use Markdown and must not exceed two paragraphs. A body is mandatory for medium or large commits: explain what changed and why, including relevant tradeoffs or context. Treat a commit as medium or large when its purpose or consequences cannot be understood from its title alone, such as a substantial behavior change, a multi-file implementation, or a non-obvious refactor; when in doubt, include a body. Small, self-explanatory commits may omit it.

Shape the history for review:

- Make at least one focused, accurately scoped commit for each project changed or introduced and each layer touched. Include associated tests, documentation and supporting changes with their logical implementation where practical; repository-only changes without a project still need focused commits.
- Make commits atomic: each represents a coherent change, ordered with dependencies before their consumers. Each commit must compile independently as a complete tree at that point in history, not merely after later commits. Plan boundaries accordingly; verify the final commit sequence by building each affected commit or otherwise obtaining equivalent evidence, without repeating unrelated full test suites. Report any commit whose compilation could not be verified rather than claiming it passed.
- Fold follow-up fixes to work still on the branch into the commit that introduced it. This includes formatting, analyzer and review fixes. Use `git commit --fixup=<commit>`, then `git rebase -i --autosquash <base-commit>` when the worktree/index are safe and the history is yours to rewrite; do not automatically stash user changes or rewrite shared history. If unsafe, report the pending fixup and ask.
- Fold version and release-note changes into the appropriate implementation commits. Shared dependent-package bumps have one assigned owning commit; do not duplicate them across parallel tasks. Finalize only after the release plan and validation pass.

Prefer `<group>/[#<issue>/]<snake_case_description>`, such as `feature/#123/agent_skills` or `fix/banner`. Omit the issue segment when unavailable.

## Publishing packages (maintainers)

Every push to `main` runs the NuGet workflow; it can also be started manually to retry publication or, with an explicit baseline, reviewed head, bump and confirmation, create a release commit. Before enabling it, repository owners must configure the dedicated release GitHub App, its protected `release-publish` environment, NuGet trusted publishing and the separate `main` rulesets described in the [GitHub Package Publishing guide](../docs/portal/guides/github-package-publishing.md). The workflow uses OIDC to obtain a temporary NuGet API key; it does not use a long-lived `NUGET_API_KEY` secret. Protect `main` and require reviewed pull requests and passing checks; only the release App may bypass the review/check ruleset, never the force-push or deletion protections.

Each project under `src/` has its own `<Version>`. Release policy is **one coordinated final version per package per pull request**, relative to the recorded fixed PR base, not one increment per change or phase. For each package, select the highest bump required by any of its own changes or applicable transitive dependency cascades, subject to initial-version exemptions. Count bumps received through dependencies as existing bumps. Repository-only changes such as contribution guidance do not require a package release. PR release checks verify dependent propagation but do not decide whether a source change needs a release; contributors must classify that impact.

### Plan deterministic cascades before applying them

1. Record each directly changed package's baseline and current version, any earlier branch bump, publication status, required bump kind and reason. Use patch for fixes, minor for compatible features, major only for justified breaking changes. Propagate the required kind to every transitive package dependent; a dependent needs at least the strongest kind required by its own changes and all upstream cascades. Assign one owner for every resulting package/version and note.
2. Reuse an existing branch bump that meets the full requirement. Do not bump it again for a later task or add an explicit dependent bump after a cascade already covered it. If the existing bump is insufficient, pause and agree a revised baseline-relative release plan rather than silently stacking increments or preserving an insufficient version.
3. Prefer `make release_bump RELEASE_PROJECT=<Project> RELEASE_BUMP=patch|minor|major` for a single root whose cascade covers the plan. It increments **current** versions of that root and all transitive package dependents with the same kind. Review the full affected set, not just the named project. For disjoint cascades, process dependency-first with project-name tie breaking; record results in the ledger before the next call.
4. For independently changed roots with overlapping dependent sets, plan the union first. If one root already covers the others at their required kind, invoke only that root. Otherwise use `make release_bump RELEASE_PLAN='A=major,B=minor' RELEASE_BASE=<base-commit>`: it computes the strongest cascade reaching each package against the baseline, without stacking dependent increments. Review initial-version exemptions and pass their project names explicitly with `RELEASE_EXEMPT` only after confirming they have never been published.
5. The planned operation retains sufficient prior bumps and rejects insufficient ones or inconsistent propagation before writing; publication status is not detected automatically. If the intended plan cannot be expressed safely, stop and obtain a maintainer-approved revision. A more conservative common bump requires explicit justification and approval; a major is never a coordination shortcut. Do not invent flags, hand-edit versions, reset another person's changes or silently accept redundant final increments.

For example, if roots A and B share dependent C, do not call the single-root increment twice. A plan with `A=major,B=patch` gives C a major while B receives only a patch; the tool checks the combined graph before writing.

“Once per pull request” describes the final release decision and avoidance of redundant increments, not an impossible guarantee of one physical file write: generators or an agreed correction may touch a file again. During a multi-phase or multi-step agent plan, extend the ledger as scope evolves but defer all bumps until the whole plan is integrated and the user explicitly confirms the final release plan. If scope changes after confirmation, pause and obtain renewed confirmation for a revised baseline-relative plan; reuse adequate prior bumps rather than stacking increments or undoing user work.

Keep a never-published package at its initial version (for example `1.0.0`), including packages affected only as dependents. Automation packages introduced or renamed on this branch likewise remain at initial `1.0.0`. Identify these exemptions **before** running tooling. The planned operation accepts reviewed `RELEASE_EXEMPT` project names; pass the same `RELEASE_EXEMPT` to `make validate_release` (or `--ReleaseExempt` to `ValidateLocalRelease`) so exempt dependents are not required to be bumped. Do not generate a broad bump and then revert whole project files or manually edit XML.

Changing any public automation in-code default is a breaking change, even if otherwise additive. For published packages, require the appropriate major bump and dependent handling. For initial-version exemptions, document the breaking classification without bumping the package. Do not omit the classification to satisfy a version constraint.

### Commit, generate notes, validate

- Commit the implementation and planned versions first (provisionally for agents). Use `make release_notes RELEASE_BASE=<base-commit>` to add a missing entry under `## Releases` in each affected package's `RELEASE-NOTES.md`, including dependents. Review the generated content for the current version and complete branch impact; the generator leaves existing entries untouched, so update owned release-note text when needed.
- Fold release-note changes into the appropriate commits. The final validation includes `ValidateLocalRelease --ReleaseBase <base-commit>` in the shared build invocation, or `make validate_release RELEASE_BASE=<base-commit>` once. This validates current project versions; the notes generator reads committed history. Do not require release validation before every provisional commit and again after each note.
- Fold remaining owned fixes safely, preserve the validated final tree, and report checks accurately. All final release gates must pass before submission; provisional commits do not bypass them.

NuGet versions are immutable: changes with an already-published version will not be published because the publisher skips duplicates. After merging, the workflow uses the Anarchy `Publish` target to pack all source projects, validate the batch and push packages in dependency order. A failed push stops the remaining packages but cannot roll back those already pushed; fix the issue and rerun without release inputs to skip published versions. Feed indexing can delay availability. See the [NuGet build guide](../docs/portal/guides/automation-builds.md#nuget-packages).
