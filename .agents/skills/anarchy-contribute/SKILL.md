---
name: anarchy-contribute
description: "Contributing to the Anarchy Toolkit repository as an agent: integrated phase validation, safe scoped commits and fixups, coordinated cascading versions, release notes after source commits, generated artifacts and pull request descriptions. Use whenever changing, committing or preparing a pull request in this repository."
---

# Contribute to Anarchy Toolkit

`.github/CONTRIBUTING.md` sets the repository's shared final contribution requirements. Agents may use the
repository-local phase workflow's different execution order to limit context and avoid duplicated validation while
meeting those same requirements. Report any actual disagreement rather than using it as a bypass. Higher-priority
harness constraints and the user's authorized scope still apply.

## When to use

- When changing this repository, especially published packages under `src/`.
- Before committing or preparing a pull request.
- For every multi-phase or multi-step plan, also read and follow the repository-local
  `.agents/skills/anarchy-phase-workflow/SKILL.md` directly by default. That local file, not a same-name global skill,
  defines the agent order here; neither skill is distributed boilerplate.

## Ground rules

- Inspect the initial worktree, index, history and versions. Preserve tracked, untracked and ignored user work: never
  stage, overwrite, move, revert or discard changes you did not make without permission. Stage explicit paths, or only
  owned hunks in mixed files; never `git add -A` or `git commit -a`. Do not stash user work to clean the tree.
- Follow `docs/portal/contributing/README.md` and the conventions listed in `AGENTS.md`; here they are required. A
  choice shaping the packages gets an ADR in `docs/portal/decisions/`.
- Before planning or accepting a change that reacts to a reported failure, follow
  [Reported failures](../../../docs/portal/contributing/README.md#reported-failures): fix the template or default that
  produces it before adding a check.
- Subagents own non-overlapping implementation files, not formatting, checks, commits, generated artifacts or release
  commands. The coordinator integrates dependent tasks and owns shared release/version files and final validation.
- Public automation in-code default changes are breaking: published packages need the appropriate major bump and
  dependent handling. Automation packages introduced or renamed on this branch stay at initial `1.0.0`; document the
  breaking classification without bumping them. Never use a major merely to simplify a cascade.
- Never disable hooks, analyzers, tests, release checks or CI, add exclusions to conceal failures, or report a deferred
  check as passed. If checks or commits are prohibited, stop at that boundary and report what remains.

## Agent execution order

1. Inspect the branch and, before any commit, create a branch from `main` if not already on an appropriate work branch;
   never commit directly on `main`. Record scope, file ownership, required checks and a fixed base commit (normally the
   merge base with `main`). Inspect earlier branch bumps and collect direct package impacts plus transitive dependents
   in one coordinator-owned ledger.
2. Implement and integrate the plan's phases, including tests and documentation. Do not check after every item or
   commit. Perform necessary generation after the inputs are integrated, before checks consuming those artifacts.
3. Maintain the release ledger throughout the plan using [CONTRIBUTING's cascade procedure](../../../.github/CONTRIBUTING.md#plan-deterministic-cascades-before-applying-them).
   For a multi-phase or multi-step plan, do not bump at individual phase boundaries: wait until all planned implementation
   is integrated, resolve overlaps, initial-version exemptions and earlier bumps, and present the final baseline-relative
   plan for the user's explicit confirmation. Without confirmation, stop before bumping and report the remaining work.
   If scope changes after confirmation, pause and obtain renewed confirmation for a revised plan. A command requiring a
   clean committed head may need focused provisional commits or a clean isolated worktree; never include unrelated user
   changes just to satisfy that precondition.
4. At the end of a multi-phase or multi-step plan, after the user's confirmation, apply the agreed baseline-relative
   release plan and review the complete generated version diff against the ledger. Reuse sufficient earlier bumps,
   including dependent bumps; do not run a release increment for every task or package.
5. Commit implementation and versions provisionally, when authorized, with the project/layer boundaries below. As the
   next release step, `make release_notes RELEASE_BASE=<base-commit>` reads those commits and adds missing entries to
   each affected package's `RELEASE-NOTES.md`, dependents included. Review the complete branch notes: existing version
   entries are not automatically refreshed. Fold owned note changes into their owning commits. Skip bumps and notes when
   no package release is needed.
6. Select and run only checks applicable to the changed inputs as described below, plus explicit plan and CI
   requirements. If C# files changed, start with `make lint_fix` directly and review formatter changes; if the work is
   non-C# only, skip it. Fix failures and rerun only affected checks with their needed prerequisites. One successful
   pass over final inputs is the goal, not permission to skip a failed gate.
7. Fold owned formatter, analyzer and review fixes into their originating commits safely. Changes after validation
   require affected checks again; a history-only rewrite preserving the tree does not. Verify the final commits are
   atomic, dependency-ordered and individually compilable as described below. Provide the PR text and actual results
   after all owned changes are committed. Do not push, publish or open the PR unless asked.

## Final validation and generation

- Choose checks from the actual changes and affected inputs. Documentation-only work does not require C# formatting,
  a Release build, layering, package hierarchy or tests unless the documentation is an input to those checks; validate
  affected docs, generated copies and skills instead. Skill changes require `ValidateAgentSkills`. Project files,
  references, dependencies, build configuration, templates and other non-C# inputs can affect compilation,
  architecture or behavior: run the relevant checks when they do. Honor explicit plan and CI requirements, and report
  skipped checks and why. Do not equate unrelated user work with the scope being validated.
- If the work changes only non-C# files, skip `make lint_fix`: it formats C# code, not those files. When C# files are
  changed, run **`make lint_fix` directly**, not `make lint` first. Inspect safety before running a solution-wide
  formatter: if unrelated user work could be rewritten, use a clean isolated worktree of the intended commits, or ask.
  Review its output and diff, address files or diagnostics it could not fix automatically, and rerun the affected
  formatting check when necessary. Stage only owned changes. A successful `lint_fix` covering the final inputs with no
  unresolved issues satisfies the local formatting gate; do not run `make lint` or `Lint` again merely to duplicate it.
  Independently required CI checks still apply.
- Before adding end-to-end tests for `Anarchy.Toolkit.Automation*`, apply CONTRIBUTING's end-to-end cost rule:
  anything that spawns `dotnet` is reserved for broad scenarios (a generated solution builds, a host answers, a Make
  target reaches the build). Business rules, plans, templates, generated files, options and validation get unit tests
  calling the CLI in process. Extend an existing end-to-end scenario rather than adding one, and justify any new
  end-to-end coverage (with its measured cost) in the pull request description.
- When all of the following checks are applicable, use one shared build invocation; otherwise include only the
  applicable targets (for example, `ValidateAgentSkills` alone for skill-only changes):

  ```bash
  dotnet run --project build/_build.csproj -- CheckLayering CheckPackageHierarchy TestUnit --Configuration Release
  ```

  `TestUnit` reaches `Compile`, so this includes the Release warnings-as-errors build when needed; do not also run a
  redundant standalone solution build. Append relevant `TestIntegration`/`TestEndToEnd` targets and plan/CI checks.
  For release work, append `ValidateLocalRelease --ReleaseBase <base-commit>`; alternatively run
  `make validate_release RELEASE_BASE=<base-commit>` once. Consolidate applicable targets rather than invoking Make
  wrappers repeatedly and rebuilding the build project for every check.
- Reuse outputs only when inputs have not changed. For a failing-target rerun with valid unchanged outputs,
  `--skip Restore Compile` or `cd tests/Unit && dotnet run -c Release --no-build -- -class "*MyTest"` avoids redundant
  work. Source/project/generated-code changes require the affected compilation/prerequisites again.
- Projects, references or package dependencies changed: generate `docs/portal/dependency-map.html` once after
  integration (`GenerateDependencyMap` or `make dependency_map`); commit the relevant output. Same-layer exceptions
  need their reason in `build/PackageHierarchy.cs`.
- Fallout parameters or targets changed: include the regenerated `.fallout/build.schema.json`.
- Make targets changed: update their skill's hand-written guidance, then `make skills_sync`; add `ValidateAgentSkills`
  to the final batch (or `make skills_validate`). Adding/changing skills alone also requires validation, but not command
  synchronization when coverage is unchanged. Keep generated command tables generator-owned. Every skill needs a
  unique lowercase-letter/digit/single-hyphen name matching its directory (up to 64 characters) and a nonempty
  description (up to 1024 characters). Workflow-only skills need no artificial command table.
- Copied conventions, decisions or bundled guides changed: run `make skills_docs_sync` once after integration and
  include the generated references with their inputs.
- `skills_validate` skips Git-ignored `.mk` target files (untracked, non-ignored ones still count), but ignored local
  `SKILL.md` files in skill directories can still be discovered. Unrelated skills can pollute validation; running
  `skills_sync` there can then contaminate distributed command tables. Never change, move, delete or stage those user
  files, weaken validation or regenerate tables to include unrelated content. Report the local failure and discovered
  inputs separately from validation in a clean isolated checkout of the intended commits. An isolated pass can
  distinguish local contamination from a repository defect; it does not mean the original worktree passed. Summarize
  successful checks concisely while keeping failure diagnostics and logs.

## Versions: one coordinated release decision per branch

Use the release ledger to record baseline/current/final versions, publication status, required bump kind and reason,
transitive dependents, prior branch bumps and owning commits. For each package, select one final bump relative to the
pull request base: the highest required by any of its own changes or applicable transitive dependency cascades, subject
to initial-version exemptions. Repository-only contribution guidance needs no bump.

- Prefer deterministic cascades using `make release_bump RELEASE_PROJECT=<Project> RELEASE_BUMP=patch|minor|major`.
  A single root covering the full plan needs only one call. Disjoint cascades use dependency-first ordering with
  project-name tie breaking. Count dependent bumps; do not add a separate bump for a covered package.
- Overlapping roots need a union plan, not parallel commands. Use
  `make release_bump RELEASE_PLAN='A=major,B=minor' RELEASE_BASE=<base-commit>` for a baseline-relative mixed-severity
  cascade: each dependent gets the strongest applicable bump. The tool retains sufficient prior bumps and rejects
  insufficient ones. Do not use a whole-branch major for an unrelated package's breaking change.
- Keep never-published packages at their initial version, including exempt dependent packages. Verify publication
  status yourself and pass reviewed project names via `RELEASE_EXEMPT`; pass the same `RELEASE_EXEMPT` to
  `validate_release` (or `--ReleaseExempt` to `ValidateLocalRelease`). If a plan cannot be applied safely, stop for a
  revision;
  do not hand-edit XML, blindly stack increments or reset user work.
- “Once” means one justified final version relative to the pull request base, not one increment per change and not a
  promise of one physical file write. In a multi-phase or multi-step plan, defer bumps until all planned implementation
  is integrated and the user explicitly confirms the final plan; follow the bump with release notes. If scope changes
  after confirmation, pause for renewed confirmation of a revised plan and reuse adequate bumps rather than stacking
  increments. The final validation must cover dependent propagation.

## Branch and commits

- Work on a branch from `main`, never commit directly on `main`. Reuse an appropriate existing work branch; otherwise
  create one before committing: `<group>/[#<issue>/]<snake_case_description>`, e.g. `feature/#123/agent_skills` or
  `fix/banner`.
- Commit titles: `type(scope): Description`, description starting uppercase; use `feat`, `fix`, `docs`, `test`, `build`,
  `ci`, `chore`, `refactor` or `revert`, with `!` before the colon for breaking changes. Plain text only: apostrophes
  around existing class/object/file names are the only formatting. A body follows a blank line, may use Markdown and
  must not exceed two paragraphs. Medium and large commits require a body explaining what and why, with relevant
  tradeoffs or context. If the title alone cannot convey the purpose or consequences (e.g. a substantial behavior
  change, multi-file implementation or non-obvious refactor), include one; when in doubt, include one. Small,
  self-explanatory commits may omit it.
- At least one focused, accurately scoped commit per project changed or introduced and per layer touched; keep tests,
  documentation and supporting changes with their logical implementation where practical. Repository-only work still
  needs focused commits. Assign a shared dependent-package bump to one owning commit instead of duplicating it.
- Make commits atomic and order dependencies before consumers. Each commit must compile independently as a complete
  tree at that point, not just after later commits. Verify the final commit sequence by building each affected commit or
  obtaining equivalent evidence; for documentation-only commits, reuse an existing valid build with unchanged build
  inputs rather than rebuilding. Avoid repeating unrelated full test suites. Report unverified commit compilation.
- Fold same-branch fixes (including formatting, analyzer findings, notes and review feedback) into their originating
  commits using `git commit --fixup=<commit>` and `git rebase -i --autosquash <base-commit>` only when the index,
  worktree and ownership permit it. Do not automatically stash user changes or rewrite shared history. If unsafe,
  report the pending fixup and ask. Finalize only after the release plan and validation pass.

## Pull request

After all owned changes are committed, provide a ready-to-paste conventional scoped title and description following
`.github/pull_request_template.md`: what and why, actual validation results, and each checklist item ticked or
explained. Always output the description as raw Markdown inside a fenced code block (use a fence longer than any fence
it contains, e.g. four backticks), so it can be copied without rendering; give the title in its own code block.
Distinguish skipped, blocked and failed checks from passes. Preserve unrelated work and do not imply that provisional
commits bypass final gates.
