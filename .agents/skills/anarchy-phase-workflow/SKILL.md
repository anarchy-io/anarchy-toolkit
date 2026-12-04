---
name: anarchy-phase-workflow
description: "Use by default for every multi-phase or multi-step plan in the Anarchy Toolkit repository: coordinate ownership, integrate before validation, minimize context and duplicated checks, plan releases, and produce atomic, dependency-ordered, individually compilable commits."
---

# Anarchy phase workflow

For every multi-phase or multi-step plan **in this monorepo only**, read and follow this repository-local skill by
default together with `anarchy-contribute`, even for a serial plan. `AGENTS.md` selects this file over a same-name
global skill. `.github/CONTRIBUTING.md` sets the shared final contribution requirements; this skill specifies the
agent execution order to keep context low and avoid duplicated validation, not an exemption from those requirements.
Higher-priority harness constraints and the user's authorized scope still apply. The active plan sets scope and
additional checks, not permission to bypass required gates. Do not copy this skill into `src/Automation/Boilerplate`
or change any global installation as part of repository work.

## Ownership and parallel work

- Inspect the initial worktree, index, branch history and versions. Record pre-existing tracked, untracked and ignored
  work relevant to the task. Never stage, overwrite, move, revert or discard someone else's work without permission.
  Stage explicit paths, or only owned hunks in a shared file; never use `git add -A` or `git commit -a`.
- Split independent tasks among subagents when delegation is allowed. Assign non-overlapping file ownership and report
  dependencies; integrate dependent tasks sequentially. If the harness does not support delegation, work serially.
- Prefer the configured GitHub Copilot provider when available and permitted. Use automatic model selection through
  that provider when the harness does not expose a model override; never invent model IDs, require an unsupported
  override or silently switch providers. Work serially or ask if a required provider is unavailable.
- Subagents edit only their assigned files. They do not run checks, formatting, commits, release tooling or version
  bumps; they report changed files, suggested validation, semantic impact and risks to the coordinator.
- The coordinator alone owns shared release/version files, generated outputs, integration, history and validation.
  Collect package impacts across all tasks before touching versions; a subagent must not bump its own package.

## Agent order

1. **Plan**: inspect the branch and, before committing, create a branch from `main` if not already on an appropriate
   work branch; never commit directly on `main`. Record the fixed base commit (normally the branch's merge base with
   `main`), ownership, required checks and a release ledger: each directly changed package, justification,
   baseline/current version, transitive dependents, prior branch bumps, proposed final version and owning commit.
   Repository-only guidance changes need no package bump.
2. **Implement and integrate** each phase's tasks, tests and documentation across the entire plan. Do not run checks
   after each item or commit. Inspect diffs as you work. Update hand-written make-target skill guidance if applicable;
   keep generated tables generator-owned. The coordinator runs necessary generators once their inputs are integrated.
3. **Prepare and confirm the final release plan** using CONTRIBUTING's cascading-bump rules. Maintain the ledger as
   requirements evolve, but do not bump after individual steps or phases. Wait until all planned implementation is
   integrated, resolve overlapping roots and prior bumps, and present the final baseline-relative plan for the user's
   explicit confirmation before applying any bump. Without confirmation, stop before bumping and report remaining work.
   If scope changes after confirmation, pause and obtain renewed confirmation for a revised plan. Never use a major
   merely to simplify coordination. If automation requires a clean committed head, make focused provisional commits of
   owned work first, or use a clean isolated worktree containing only intended commits; do not stash or commit user work.
4. **Apply the confirmed release plan** at the end of the plan, not once per task or phase. Review generated version
   hunks against the ledger, including cascade-only packages and those that must stay at their initial version. Reuse an
   adequate prior bump; stop for a revised plan if it is insufficient. No hand-edited versions.
5. **Commit implementation and versions provisionally**, when committing is authorized. Use conventional scoped titles,
   a mandatory explanatory body for medium or large commits, and at least one focused commit per project changed or
   introduced and per layer touched. Plan atomic commits in dependency order, each compilable as a complete tree at that
   point. As the next release step after the bump, generate release notes only after their source commits and versions
   exist: `make release_notes RELEASE_BASE=<base-commit>`. Review the complete branch entry, not just newly generated
   text; existing entries are not automatically refreshed. Fold notes into their owning commits. Skip bumps and notes
   when no package release is needed.
6. **Validate the integrated plan once** using only checks applicable to its changes and affected inputs, as described
   in `anarchy-contribute`, plus explicit plan and CI requirements. Documentation-only work does not require a Release
   build, C# formatting, layering, hierarchy or tests unless it affects their inputs; skill changes require skill
   validation. Projects, references, dependencies, build configuration and templates may require code checks even if
   no C# file changed. Report skipped checks and why. If the work changes only non-C# files, skip `make lint_fix`; when
   C# files are changed, start with `make lint_fix` directly. If solution-wide
   formatting could rewrite unrelated user work, use a clean isolated worktree containing only intended commits, or ask
   first. Review its output and diff without discarding user edits; address any files or diagnostics it could not fix
   automatically and rerun the affected formatting check when necessary. A successful `lint_fix` covering the final
   inputs with no unresolved issues satisfies the local formatting gate: do not run `make lint` or `Lint` again merely
   to duplicate it. Independently required CI checks still apply. Include relevant generated outputs and run release
   validation against the same fixed base. Do not repeat the entire suite per task, package or commit.
7. **Finish history safely**: fold owned formatter, analyzer and review fixes into their originating branch commits,
   using fixups/autosquash only when the index/worktree and ownership permit it. Changes after validation invalidate
   affected results: rerun only the affected checks (and prerequisites when inputs changed). A history-only rewrite
   that preserves the final tree does not require rebuilding the final tree. Verify the final sequence is atomic and
   dependency-ordered and each affected commit compiles, by building each commit or obtaining equivalent evidence; for
   documentation-only commits, reuse an existing valid build with unchanged build inputs instead of rebuilding. Report
   any unverified commit compilation without repeating unrelated full test suites. Then provide the PR title,
   description and check summary.

If the user prohibits checks or commits, stop before those steps and report exactly what remains unvalidated or
uncommitted. Provisional commits are not a claim that validation passed and must not be pushed as a way around gates.
Do not disable hooks, analyzers, tests, release checks or CI, add exclusions to conceal failures, or claim a skipped
check passed. Publishing, pushing and opening a PR still require the user's authorization.

## Cascades and the once-per-branch rule

For each package, select one final bump relative to the pull request base: the highest required by any of its own
changes or applicable transitive dependency cascades, subject to initial-version exemptions. “Once” means one
coordinated final version, not one bump per change or a promise that current tooling can write every file only once.
Defer bumps until all planned implementation is integrated and the user explicitly confirms the final release plan;
follow with release notes. Count dependent bumps as bumps. Prefer a single
`make release_bump RELEASE_PROJECT=<Project> RELEASE_BUMP=patch|minor|major` when that root's cascade covers the plan;
otherwise follow CONTRIBUTING's union/overlap procedure. Do not run a separate bump for a package already covered by
that cascade. For disjoint cascades, use a stable dependency-first order with project-name tie breaking.

For overlapping roots, `make release_bump RELEASE_PLAN='A=major,B=minor' RELEASE_BASE=<base-commit>` computes the
strongest cascade per package against the baseline. It retains sufficient prior bumps and rejects insufficient ones.
The caller must review publication status and supply `RELEASE_EXEMPT` only for confirmed never-published packages;
pass the same `RELEASE_EXEMPT` to `validate_release` (`--ReleaseExempt` in a shared build invocation). Never solve a
failed plan by stacking commands, inflating a major, resetting other people's versions or hand-editing XML.

## Output and generated-file safety

Keep successful check output to a concise summary; retain full failure diagnostics and logs. Batch independent build
targets into one invocation rather than repeated Make wrappers. Never suppress nonzero exit status or hide a failure.
`skills_validate` skips Git-ignored `.mk` target files (untracked, non-ignored ones still count), but ignored local
`SKILL.md` files in skill directories can still be discovered. Unrelated skills can pollute validation; `skills_sync`
in that worktree can then contaminate distributed command tables. Never modify, move, delete or stage those user
files, weaken validation or regenerate tables to include unrelated content. Report the local failure and its
discovered inputs separately; use an isolated clean checkout of the intended commits to distinguish repository
failures if needed. Report its result as isolated: an isolated success does not make the original worktree pass. Do
not add a generated command table to this skill: it owns no Make targets.
