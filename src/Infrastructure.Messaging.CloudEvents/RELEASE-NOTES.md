## Releases

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Update dependencies for the current package release.

### 2.1.0

- feat(Core)!: Add health and telemetry extension points

### 2.0.0

- **Breaking:** extension classes take the `Extensions` suffix under `Extensions/<extended namespace>/`, helpers live in `Helpers/<Subject>/`, and their namespaces follow those folders: update `using` directives.
- **Breaking:** depends on the new major versions of `Core` and `Core.Events`.

### 1.0.0

- Introduce injectable, per-property customizable CloudEvents 1.0 mapping for event envelopes and broker-neutral messages, with structured JSON and custom attributes.
