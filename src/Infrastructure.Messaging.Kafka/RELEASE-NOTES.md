## Releases

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Document the correlation enricher from `Infrastructure.CorrelationId`.
- Update dependencies for the current package release.

### 2.1.0

- Support outbound message enrichers and keyed publisher overrides.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams

### 2.0.0

- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- **Breaking:** the Kafka header exceptions move to `Helpers/MessageBroker/Exceptions/`.
- **Breaking:** depends on the new major versions of `Core` and `Core.Messaging.Abstractions`.

### 1.0.0

- Introduced a Kafka message publisher, inbound mapping and dependency-injection module.
