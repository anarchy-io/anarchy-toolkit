# Anarchy.Toolkit.Core.Messaging.Abstractions

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Core · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Contracts and message types for publishing and receiving broker messages without coupling application code to a broker.

```bash
dotnet add package Anarchy.Toolkit.Core.Messaging.Abstractions
```

- Depend on `IMessageBrokerPublisher` for outbound publishing.
- Model inbound and outbound messages and construct outbound messages with `OutboundMessageBuilder`.
- Supply a concrete broker adapter, such as [Infrastructure.Messaging.Aws](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Messaging.Aws) or [Infrastructure.Messaging.Kafka](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Messaging.Kafka), at the composition root.

## When to use it

Reference these contracts in application code that publishes messages but should not know whether SNS, SQS, Kafka or another broker sends them. The package defines the message shape and publishing interface; it does not connect to a broker or consume messages on its own.

## How to use it

Create an outbound message from an already serialized body and pass it to an injected publisher. The destination and optional source are application-defined names:

```csharp
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;

var builder = new OutboundMessageBuilder("users", source: "oauth");
var message = builder.Build("{\"userId\":123}");
await publisher.PublishAsync(message, cancellationToken);
```

Register a concrete `IMessageBrokerPublisher` in the host and resolve the appropriate keyed publisher. The builder also accepts partition keys, optional deduplication IDs and attributes; enum destinations are resolved through their descriptions. An inbound message's `BrokerReference` is an opaque broker location, not necessarily an acknowledgement token. Batch publishing can report per-chunk outcomes and may throw if any chunk fails, so handle partial success deliberately.

Implement `IOutboundMessageEnricher` to add attributes to every published message; the Toolkit's SNS, SQS and Kafka publishers run all registered enrichers in registration order before building the transport request. `OutboundMessageEnrichment.WithAttributeIfMissing` helps keep caller-set values. `MessageBrokerPublisherKeys` names the keyed publishers: `topic` (SNS), `queue` (SQS) and `kafka`.

See the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
