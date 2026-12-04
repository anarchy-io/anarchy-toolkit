## Releases

### 2.2.1

- feature(linting): Configure Sonar globally
- patch: Reformat all packages according to new linting extensions
- chore(release): Bump the reformatted packages and Automation

### 2.2.0

- Update dependencies for the current package release.

### 2.1.0

- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams

### 2.0.0

- **Breaking:** `KafkaTestConsumer` moves to `Helpers/MessageBroker/` with a matching namespace.
- **Breaking:** depends on the new major versions of `Testing` and `Infrastructure.Messaging.Kafka`.

### 1.0.0

- Introduced a Kafka record fixture and real-broker test consumer.
