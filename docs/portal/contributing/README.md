# Contributing Conventions

The rules for code in the Anarchy I/O Toolkit repository. Unlike the [conventions for adopters](../conventions/README.md), these are **required**: they are enforced by the build and in review, and a pull request that breaks one is not merged.

> **Process lives in [CONTRIBUTING.md](https://github.com/anarchy-io/anarchy-toolkit/blob/main/.github/CONTRIBUTING.md).** Branches, commit messages, history shaping and version bumps are described there, and it wins on any disagreement with this page. Coding agents get both through `AGENTS.md` and the `anarchy-contribute` skill.
{: .notice--warning}

## Every convention is a rule here

Each [adopter convention](../conventions/README.md) applies in full, without its *Opting out* section:

| Convention | Enforced by |
|---|---|
| [Layering](../conventions/layering.md) | `make check_layering` (CI), the [dependency map](../guides/architecture.md#dependency-map) |
| [Naming](../conventions/naming.md) | Review |
| [UseCases and Aggregates](../conventions/usecases-and-aggregates.md) | Review |
| [Code Organization](../conventions/code-organization.md) | Review |
| [Dependency Injection](../conventions/dependency-injection.md) | Review |
| [Observability](../conventions/observability.md) | Review |
| [Async](../conventions/async.md) | Review |
| [Exceptions](../conventions/exceptions.md) | Review |
| [Enums](../conventions/enums.md) | Review |
| [Endpoints](../conventions/endpoints.md) | Review |
| [Testing](../conventions/testing.md) | Review; unit tests on every pull request |

## Rules that only apply to the toolkit

### Packages

- **Follow the [values](../decisions/README.md#values).** In particular: packages are domain-free (no business enums, entities or destinations), vendor-neutral (company specifics go behind extension points) and standalone (every dependency restores from nuget.org).
- **Test-only libraries stay in `Testing.*` kits.** No production project references [AwesomeAssertions](https://awesomeassertions.org/), [Moq](https://github.com/devlooped/moq) or xUnit.
- **One README per package.** `src/<Project>/README.md` describes the package and links to `RELEASE-NOTES.md`, which has a note per published version. The copies under `docs/portal/packages/` are generated.
- **New packages are listed** in the [Package Catalog](../packages/README.md), named after their layer (`<Layer>.<Name>`): `Core`, `Infrastructure`, `Bootstrap`, `Runtime`, `Automation`, plus the `Testing.*` kits.
- **Package names follow the dependency hierarchy.** Within a layer, a package may only reference its name ancestors (`Runtime.Web.MockServer.Ui` to `Runtime.Web.MockServer`, `Runtime.Web` or `Runtime`), so a feature family such as `Infrastructure.Persistence.Db.*` shows its shared parent in its name. A project may always reference a lower layer; any other same-layer reference is an entry, with its reason, in `build/PackageHierarchy.cs`. `make check_package_hierarchy` and its unit test enforce it. This is a rule of the toolkit's own monorepo, which uses prefix layering; it is not part of the [adopter conventions](../conventions/README.md) and is never imposed on solutions that use folder-mode layering.
- **Versions are bumped with `make release_bump`**, never by hand, and validated with `make validate_release`.

### Build and code quality

- **The build that counts is Release with warnings as errors:** `dotnet build Anarchy.Toolkit.sln -c Release`. Analyzer findings only show up there.
- **`make lint`** passes; `make lint_fix` applies the formatting.
- **Package versions** are centrally managed in [`Directory.Packages.props`](https://learn.microsoft.com/nuget/consume-packages/central-package-management); respect the compatibility notes in it.

### Tests

- Unit tests run on xUnit v3 and [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro) in `tests/Unit/`, with folders mirroring the `src/` projects; tests that drive real tools (Git, the .NET SDK) go to `tests/Integration/`, and those that run a user-facing entry point (the CLI, the packaged Makefile and scripts) to `tests/EndToEnd/`.
- Be critical about end-to-end coverage for `Anarchy.Toolkit.Automation*`: each test that spawns `dotnet` (building or
  running a generated solution, the build host or the CLI as a process) costs tens of seconds, and builds of repository
  projects are serialized. Cover business rules, plans, templates, generated files, options and validation with unit
  tests (`ToolkitSolutionFixture`, `ScriptedPrompter`, fakes) that call the CLI in process. Keep end-to-end tests for
  broad scenarios only a real process proves (a generated solution builds, a host answers, a Make target reaches the
  build); extend an existing scenario before adding one, and justify any new one in the pull request.
- Pass `TestContext.Current.CancellationToken` to calls that accept a token ([xUnit1051](https://xunit.net/xunit.analyzers/rules/xUnit1051)).

### Reported failures

Fix a defect where it is produced before guarding against it. "A rule that matters is checked by the build" is no reason to add a check where correcting a default is smaller. Before accepting a change that reacts to a reported failure:

1. Reproduce it on a freshly generated solution, with no edits beyond the ones the report needs.
2. If generated files or defaults produce it, fix the template or the default. Add a build check only for what the toolkit does not generate and cannot fix.
3. Before ruling out a fix because a tool refuses something, look for that tool's own option.
4. Prefer the change after which the adopter has nothing to do.

### Generated files and skills

- Regenerate and commit `docs/portal/dependency-map.html` (`make dependency_map`) with any new project, project reference or package dependency.
- Commit `.fallout/build.schema.json` when the build regenerates it.
- [Make](https://www.gnu.org/software/make/) targets name their agent skill with `#@`; update the skill and run `make skills_sync`. `make skills_validate` runs in CI.

### Documentation

- Guides teach, conventions recommend, decisions explain. Put new pages in the matching section: [Guides](../guides/README.md), [Conventions](../conventions/README.md) or [Decisions](../decisions/README.md), and add them to `docs/portal/_data/navigation.yml`.
- The site follows the system light/dark preference, and the masthead control sets an explicit choice. Style components with the `--site-*` variables, which follow it (see `docs/portal/assets/css/main.css`).
- A convention page keeps the same shape: banner, why (linking to a value or ADR), the rules, *Opting out or adapting*.
- A choice that shapes the packages gets an ADR in `docs/portal/decisions/`.
- Conventions, decisions and the onboarding guides also ship inside the agent skills (`make skills_docs_sync`, checked
  in CI). Agents read them without the site: keep links relative, keep the elements they look for (ordered steps, *Why*,
  *Opting out or adapting*, "Done when" checks, symptom/cause/fix tables), and update the skill's guidance when a
  page's shape changes.

## Checks before a pull request

```bash
make pull_request              # lint, the layering check and every test kind, in one build run
make check_package_hierarchy   # when you changed a project reference between packages
make skills_validate   # when you changed make targets
```

Each make target rebuilds the build project first, so to run a subset, chain the targets in one call instead of several
make targets: `dotnet run --project build/_build.csproj -- Lint TestUnit CheckLayering CheckPackageHierarchy`.
