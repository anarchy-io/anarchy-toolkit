# Anarchy.Toolkit.Infrastructure.Http

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Infrastructure · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Reusable HTTP client and repository plumbing for service integrations.

```bash
dotnet add package Anarchy.Toolkit.Infrastructure.Http
```

- Derive client repositories from `HttpRepositoryBase` or `ScopedHttpRepositoryBase`.
- Configure clients with the supplied timeout handler. MSAL certificate authentication lives in the opt-in `Anarchy.Toolkit.Infrastructure.Http.Msal` package.
- Keep application-specific endpoints and client behavior in the consuming service.

## When to use it

Use this package in an infrastructure adapter that calls an external HTTP API and needs consistent client configuration, instrumentation or authentication. It is not a generated client: your application owns endpoint routes, payload contracts and retry/idempotency decisions.

## How to use it

1. Define an application-facing interface for the downstream operations and implement it with a repository derived from the appropriate HTTP repository base.
2. Configure an `HttpClient` for the remote service and add any application-specific handlers. Supply the host's `AppTelemetry` for instrumentation.
3. Translate downstream responses and errors at the adapter boundary. Configure base addresses, credentials and timeouts per environment rather than embedding them in the repository.

Use mocks for business-rule unit tests and a controlled HTTP endpoint for integration tests that need to verify serialization, authentication and failure handling.

Monitored requests emit execution counts and durations through the injected telemetry. An HTTP response is returned
without checking its status; a non-success status is not a telemetry failure unless the caller treats it as one.

### Client configuration and handler order

Implement `IHttpAdapterSettings<TClient>` and register the configuration on a named client:

```csharp
IHttpClientConfiguration config = new HttpClientConfiguration<OrdersRepository>(ordersSettings);
config.Configure(services.AddHttpClient(config.GetClientName()))
    .AddHttpMessageHandler<OrdersAuthenticationHandler>();
```

Register `OrdersAuthenticationHandler` as a transient service. For reusable customization, derive from
`HttpClientConfigurationBase<TClient>`, implement `GetClientName()` and override `Configure(IHttpClientBuilder)`;
call `base.Configure(builder)` and chain additional builder methods. `Configure` returns the builder, so callers can
also add handlers or configure the primary handler directly. The first registered delegating handler is outermost:
requests travel in registration order and responses return in reverse order. Handlers registered after the base
configuration, including authentication handlers, are inside `HttpTimeoutHandler`; handlers registered before it are outside.

The toolkit ships no retry handler: add one from `Microsoft.Extensions.Http.Resilience` if you need it, and keep a
single timeout rather than one per layer. A workable order, outermost first: the base configuration (timeout), then
resilience, then correlation propagation (`.AddCorrelationId()` from `Anarchy.Toolkit.Infrastructure.CorrelationId`,
inside the retries so `OutgoingAttemptId = NewPerCall` gives each retry its own attempt id), then authentication, then
other headers:

```csharp
var builder = config.Configure(services.AddHttpClient(config.GetClientName()));
builder.AddStandardResilienceHandler();
builder.AddCorrelationId()
    .AddHttpMessageHandler<OrdersAuthenticationHandler>();
```

Implement `IHttpClientConfiguration` yourself when you need full control of the order.

The base configuration sets the client's base address, JSON `Accept` header and `HttpClient.Timeout` from
`DefaultTimeoutMSec`, and installs `HttpTimeoutHandler`. With the default `ResponseContentRead` completion option,
the client timeout covers both the handler pipeline and response-content buffering. With `ResponseHeadersRead`, it
does not cover subsequent body reads; bound those separately with a cancellation token.

The handler converts an inner `OperationCanceledException` whose inner exception is a `TimeoutException` to a synthetic
504 with body `{}`, but only if its incoming token is not canceled. Caller cancellation and unrelated cancellations
propagate. The incoming token combines caller cancellation, the client's timeout and pending-request cancellation, so
the handler cannot distinguish these sources: a configured `HttpClient.Timeout` generally propagates as a timeout
exception rather than a 504. Buffering occurs outside the handler, so its failures also propagate. This preserves the
body timeout and caller cancellation, at the cost of not translating every configured timeout to a 504.

### Forward an ambient value as a request header

Use `AddOutgoingHeader(name, value)` on each `IHttpClientBuilder` that needs the header. No ambient values are
forwarded by this feature unless you register it for the client. The callback runs on every send. Values that are
null, empty, blank or contain control characters are skipped, and existing headers are kept. Any added header is
removed when the inner send completes or throws. Register `AddOutgoingHeader` **after** a retry handler to evaluate
the value on each attempt, or **before** it to share the same value across retries.

The callback receives the HTTP handler's service scope, which is separate from application request scopes and can
outlive a request. Read ambient state or resolve a singleton such as `IAmazonRequestContext`. For example, in a host
where `IAmazonRequestContext` is registered, forward the AWS trace id only when it is known:

```csharp
using Anarchy.Toolkit.Bootstrap.Aws.Core.Service;
using Anarchy.Toolkit.Infrastructure.Http.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

services.AddHttpClient("downstream")
    .AddOutgoingHeader("X-Amzn-Trace-Id", provider => {
        var traceId = provider.GetRequiredService<IAmazonRequestContext>().AmazonTraceId;
        return traceId == "Unknown" ? null : traceId;
    });
```

Add headers carrying credentials only to clients that send requests to trusted destinations.

See the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/) and [architecture guide](https://anarchy-io.github.io/anarchy-toolkit/guides/architecture.html).

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Newtonsoft.Json](https://www.nuget.org/packages/Newtonsoft.Json) | Serializes request bodies (`JsonContent`) and reads responses | Yes: `ReadContentAsync` takes `JsonSerializerSettings` |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
