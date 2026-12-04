## Releases

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Follows `Bootstrap` 2.2.0 (`ModuleLibBootstrap`).

### 2.1.0

- Add an `AddAwsSystemsManagerParameterStore(environment, prefix, appNamePrefix, optional, reloadAfter)` overload, so the derived path can be optional and reload.

### 2.0.0

- Add explicit Systems Manager paths and an injectable Secrets Manager service; use registered AWS clients.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets

### 1.0.0

- Introduced the package with the AWS implementations extracted from its provider-neutral parent.
