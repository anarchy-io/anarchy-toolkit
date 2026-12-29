# 0008. Three test levels, one project per level

## Context

Repositories named their test projects differently (`Tests`, `Acceptance`, `Specs`, one per production project), so a build could not tell which tests need containers or a running mock server, and delivery ran everything or nothing.

## Decision

Tests are `Unit` (no I/O), `Integration` (one adapter against a real or mocked dependency) and `EndToEnd` (a whole application in process), each in its own project, matched by name segment. `Pack` and container publishing run only the unit tests. Other names map through `TestKindAliases`, or `IsTestProjectOfKind` can be overridden.

Code more than one level uses (fixtures, mocks, helpers, custom assertions) goes in one shared, non-executable project, `tests/Common` by default (`tests.commonProject`), which builds on the toolkit's `Testing*` packages and is referenced by every test project. Bootstrapping creates the three level projects and the common project by default, and can add a mock server host in `tests/MockServer`. Test classes take the `Test` suffix and their files mirror the path of the code they test.

Every generated test project of a level is runnable from the start: it references the test runner itself, because the build detects a test project by its own package references and does not see a runner that arrives through the common project. In the test targets it also ignores the test platform's exit code 8 (no tests ran), so that a level without tests yet passes.

## Consequences

- `make test_unit`, `test_integration` and `test_end_to_end` run the right projects with the right dependencies.
- Delivery stays fast and independent of containers.
- Repositories with other names configure aliases or rename.
- Shared test code has one home instead of being copied between levels or exposed from one test project to another.
- The first test added to a new solution runs without further setup. Until the `AllowNoTests` target is removed from a project, a run that finds none of its tests passes too.

## Alternatives considered

- **[Traits/categories](https://learn.microsoft.com/dotnet/core/testing/selective-unit-tests) inside one project.** Hides the dependencies a level needs and makes per-level runs slower.
- **Failing the build when an undetected project has tests.** Would leave the generated projects broken and make each adopter repair them, and needs a search of the sources for test attributes. The build only warns, naming the projects it skips.
