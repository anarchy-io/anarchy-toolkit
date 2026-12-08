# Anarchy.Toolkit.Testing.Core

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/) · **Pillar:** Infrastructure · **Layer:** Testing · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Shared fixtures, mockers and fakes for related Toolkit Core contracts. This opt-in package currently covers messaging, events and health metadata; it references no provider SDKs. Install it in a test project, not a shipped application project.

```bash
dotnet add <TestProject>.csproj package Anarchy.Toolkit.Testing.Core
```

## Messaging fixtures

`InboundMessageFixture.Build(...)` creates a fresh valid message with generated IDs, a minimal JSON body and a `test-source` source by default:

```csharp
using Anarchy.Toolkit.Testing.Core.Messaging.Fixture;

var inbound = new InboundMessageFixture().Build(
    message: "{\"orderId\":42}",
    source: "orders",
    partitionKey: "customer-42");
```

`OutboundMessageFixture.Build(...)` similarly creates a fresh message with a generated ID, minimal JSON body and `test-destination` destination:

```csharp
using Anarchy.Toolkit.Testing.Core.Messaging.Fixture;

var outbound = new OutboundMessageFixture().Build(
    destination: "orders",
    message: "{\"orderId\":42}",
    partitionKey: "customer-42",
    deduplicationId: "operation-42");
```

Both fixtures accept explicit IDs, body, routing metadata and attributes. The production message contracts take a read-only snapshot of supplied attributes.

## Event resources

`DomainEventEnvelopeFixture` and `PersistedDomainEventFixture` create envelopes with generic identifiers, leaving payloads, event types and consumer-specific enum values to the caller. `PersistedDomainEventFixture.Build(id, ...)` requires an explicit storage ID because that identity is assigned by the consumer's persistence system. `LocalEventEnvelopeFixture` creates a fresh in-process event envelope with optional source and timestamp overrides.

`DomainEventHandlerMocker.Mock<T>(canHandle, handleAsync)` returns a loose Moq mock of `IDomainEventHandler<T>`. The optional delegate receives the event, current state and cancellation token, so tests can capture inputs, return a state, throw or observe cancellation. If omitted, `HandleAsync` is not configured; supply the delegate when the dispatcher needs a meaningful result. `LocalEventHandlerMocker.Mock<TEvent>(handleAsync)` has a successful no-op default and the same callback-based setup for local event handlers. Both return the mock for further setup and verification.

Use `DomainEventHandlerDispatcherFixture<T>` to build the real dispatcher from handlers in explicit order. Keep the handler mocks separately when interaction verification is needed; the fixture does not mock the dispatcher or claim any behavior beyond its actual implementation.

## Health metadata

`BuildMetadataFake` provides generic test defaults for every `IBuildMetadata` field and accepts constructor overrides. It is an in-memory implementation only; use `AssemblyBuildMetadata` or the runtime build-metadata reader when testing actual assembly or embedded build metadata. `HealthCheckFake` returns a supplied `HealthCheckOutcome`, or creates a zero-duration outcome from a name and result on each invocation; it propagates a canceled token. Use it for report and endpoint composition tests without deriving a local `IHealthCheck` for each case.

## Dependency and test-level boundaries

This package depends on the Toolkit's Core event, health and messaging contracts, plus Moq. It has no AWS, Kafka, database or web SDK dependency. These doubles construct or mock contracts only; they do not prove broker delivery, database transactions or other infrastructure guarantees. Use the existing provider-specific test kits and real integration infrastructure for those boundaries.

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
