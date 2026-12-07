## Releases

### 3.1.2

- build(deps): Upgrade Dapper and xUnit
  > Upgrades Dapper to 2.1.100, removing the 2.1.79 pin, and xUnit v3 to 4.0.4 with its Visual Studio runner at 4.0.2.
- chore(release): Bump packages depending on Dapper and xUnit

### 3.1.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 3.1.0

- Update dependencies for the current package release.

### 3.0.0

- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- build(solution): Register cache packages and update tooling

### 2.0.0

- **Breaking:** types follow the new `Core` and `Infrastructure.Persistence.Db` namespaces.
- **Breaking:** depends on the new major versions of `Core.Events` and `Infrastructure.Persistence.Db`.

### 1.0.0

- Introduce relational event-store repository bases, Outbox contracts and records, a type identifier resolver, and a rollback handler.
- Support round-tripping event custom attributes through consumer-owned SQL as a JSON object.
