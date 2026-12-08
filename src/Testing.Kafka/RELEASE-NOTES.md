## Releases

### 2.3.0

- build: Treat warnings as errors by default in this repository
  > The root 'Directory.Build.props' now sets `TreatWarningsAsErrors` to `true`, so contributor commands no longer pass the flag.
- feat(Testing.Kafka): Add producer call mocker
  > Add a Moq-based Kafka producer mocker that records topics, messages and tokens and delegates outcomes without connecting to a broker. Use it in publisher unit tests; real Kafka delivery remains covered by the existing broker-backed consumer helper and integration tests.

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
