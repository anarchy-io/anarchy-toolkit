# 0014. Balance test-kit package boundaries by dependency profile

## Context

Reusable test fixtures and doubles span many Toolkit packages. A test kit per production package keeps each dependency graph small, but makes adopters install and maintain many test-package references and gives the Toolkit more projects, package metadata, documentation and release surfaces. One universal test kit has the opposite cost: every consumer can inherit unrelated dependencies, including database, broker and cloud-provider SDKs, even when its tests do not use those technologies.

Test kits are intended for test projects. Their NuGet dependencies are part of the consuming test project's graph; they do not enter a shipped application artifact unless an application project itself references the test kit. Core contracts are lightweight and often used together, while provider SDKs and their test infrastructure can be substantially heavier and independently optional.

## Decision

- Keep existing `Testing*` public API contracts compatible. Package references and dependency profiles may change when justified, but review the resulting transitive graph for every consumer of an existing package.
- Put shared, provider-neutral resources for related `Core.*` contracts in the opt-in `Testing.Core` kit. Do not create a test package for every production Core project. Accept a modest number of additional Toolkit Core dependencies in a test project when that avoids unnecessary package proliferation.
- Keep provider- and framework-specific resources in the existing focused kits (`Testing.Db.*`, `Testing.Aws`, `Testing.Kafka`, `Testing.Runtime.Web`, and related packages). Add a new kit only when a distinct dependency profile, optionality boundary or independent release need justifies it; do not make a universal kit that pulls provider SDKs into Core-only tests.
- Keep consumer-owned entities, event payloads, schemas and specialized scenarios in the consumer's test project. A reusable Toolkit resource may be published even when the Toolkit currently uses it only once; usage count is not the package-boundary rule.
- Reference test kits from test projects, not shipped application projects.

## Consequences

- Adopters using several Toolkit Core features can install one `Testing.Core` package rather than a separate kit for every Core package.
- A test project that uses only one Core helper may restore a few additional lightweight Toolkit Core packages through `Testing.Core`; this is an intentional trade-off, not a runtime application dependency.
- Provider-specific SDK dependencies remain opt-in, so Core-only tests do not acquire database, AWS or Kafka SDKs merely by using shared Core fixtures.
- The Toolkit maintains fewer overlapping Core test packages, while preserving separate dependency boundaries where the dependency cost is materially higher.
- Existing `Testing*` API contracts remain compatible. Dependency profiles can be revised if the adopter and maintenance trade-off warrants it; new package surfaces can be reorganized before publication.

## Alternatives considered

- **One test package per production package.** Rejected for related Core contracts: the adopter-facing package-reference and Toolkit maintenance overhead outweighs the modest Core-only dependency reduction.
- **Put every new resource in the existing `Testing` package.** Rejected: it would expand the dependency profile of every consumer of the foundational kit, rather than making the Core resource bundle opt-in.
- **One universal test package for Core and infrastructure providers.** Rejected: it would couple unrelated optional technologies and could bring heavyweight vendor SDKs into test projects that do not use them.
