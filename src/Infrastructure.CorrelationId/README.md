# Anarchy.Toolkit.Infrastructure.CorrelationId

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Infrastructure · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Provider-neutral correlation and attempt ID propagation for ASP.NET Core services, workers and message consumers.

```bash
dotnet add package Anarchy.Toolkit.Infrastructure.CorrelationId
```

- Access IDs through the async-flowing `CorrelationContext`.
- Add `UseCorrelationId()` to the ASP.NET Core pipeline; headers default to `X-Correlation-Id` and `X-Attempt-Id` and are configurable.
- Correlation and attempt IDs are added to standard `ILogger` scopes and the current `Activity` as tags, so logging and tracing providers can consume them without a Serilog dependency.
- Use `CorrelationContext.BeginScope()` in workers and message consumers to set IDs and open the same provider-neutral scope for an operation.

## When to use it

Use correlation and attempt IDs to connect log events and traces from the same request or retry across service boundaries. The package provides inbound HTTP middleware and a helper for non-HTTP entry points; it does not automatically configure every outgoing HTTP client or message publisher to forward IDs.

## How to use it

1. Register `ModuleCorrelationId` with the application's configuration and environment. Pass a `CorrelationIdOptions` factory to customize header names, log property names or missing-header behavior.
2. Add `UseCorrelationId()` early enough in the ASP.NET Core pipeline for later middleware and endpoints to see the context.
3. Use `CorrelationContext.BeginScope(logger, correlationId, attemptId)` around worker or message-consumer work. It sets the async-flowing context, opens a standard logging scope and adds tags to the current activity.

To forward the ids on outgoing HTTP calls, add the handler to the client: `services.AddHttpClient("orders").AddCorrelationId()`. `CorrelationIdHandler` writes the ambient ids with the configured header names, skips empty values and headers the request already carries, and removes what it added when the call completes. `OutgoingAttemptId` is `Forward` (the ambient attempt id, the default) or `NewPerCall` (a new attempt id on every send, even without an ambient context): add the handler after a retry handler for a new attempt id per retry, before it to share one.

The options, by name: `CorrelationIdHeaderName` and `AttemptIdHeaderName` (headers, default `X-Correlation-Id` and `X-Attempt-Id`), `CorrelationIdPropertyName` and `AttemptIdPropertyName` (log scope properties and activity tags, default `CorrelationId` and `AttemptId`), the message attribute names below, `Behavior` (missing incoming header) and `OutgoingAttemptId`. Every part of this package reads these names; the Serilog `Enrich.WithCorrelationId(correlationIdPropertyName, attemptIdPropertyName)` enricher takes the property names as arguments, so pass the same ones. No custom enricher is needed.

For inbound messages, use `CorrelationContext.BeginScopeFromAttributes(logger, attributes, options)`. Message attribute names are a third contract, separate from header and log property names: `CorrelationIdAttributeName` and `AttemptIdAttributeName` (default `CorrelationId` and `AttemptId`), plus `CorrelationIdAttributeAliases` and `AttemptIdAttributeAliases` (default empty). The name is read first, then each alias; the first non-empty value wins. A missing value falls back to the current context, then to a new GUID, and never throws.

For outbound messages, import `Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection` and register the opt-in `CorrelationMessageEnricher` with `AddCorrelationMessageEnricher()`. It implements `IOutboundMessageEnricher`, writes the ambient IDs using the configured message attribute names and keeps attributes the caller already set. All registered Toolkit publishers, including SNS, SQS and Kafka, run registered enrichers; none is added by default. This package references `Core.Messaging.Abstractions`, not a broker implementation.

The middleware and helper use both logging scopes and activity tags: scopes make the values available to any `ILogger` provider; tags make them available to tracing and OpenTelemetry pipelines. They do not use baggage, which would implicitly propagate values to downstream services. Use the optional `Anarchy.Toolkit.Infrastructure.Telemetry.Serilog` integration only when Serilog-specific event enrichment is needed.

The default behavior generates missing values. `IgnoreIfMissing` and `ThrowIfMissing` are available when the application instead wants to accept missing headers or reject them. Coordinate header names with upstream and downstream services.

`ModuleCorrelationId` without a factory and parameterless `AddCorrelationId()` keep existing options; they register defaults only when none are present. A factory returning options or `AddCorrelationId(options)` replaces earlier options. The `AddCorrelationId(Action<IServiceCollection>)` overload delegates registration entirely to the caller. This lets a module configure names before a default `ModuleTelemetry` is applied without losing them.

See the [observability guide](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
