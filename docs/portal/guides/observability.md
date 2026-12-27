# Observability

This guide describes how applications built on the toolkit write logs and emit metrics through `ICoreTelemetry` and `AppTelemetry`, how correlation IDs reach every log line, and how to send it all to the backend your organization uses.

> **A guide, not a rule.** This page explains how the platform works. The conventions it mentions are recommendations: see the [Observability convention](../conventions/observability.md) for the rules, why they exist and how to opt out.
{: .notice--info}

The toolkit adds **no logging or metrics backend of its own**. By default it writes through the standard Microsoft logging ([`ILogger`](https://learn.microsoft.com/dotnet/core/extensions/logging)) and .NET metrics ([`System.Diagnostics.Metrics`](https://learn.microsoft.com/dotnet/core/diagnostics/metrics)) APIs, so whatever your application plugs into them receives the toolkit's telemetry too. Optional recorders can send toolkit metrics elsewhere without changing instrumentation code.

## The building blocks

| Package | What it provides |
|---|---|
| `Anarchy.Toolkit.Core.Telemetry` | `ICoreTelemetry`: the primitives (`ILogger Logger`, `IMetricRecorder Metrics`). `AppTelemetry`: the toolkit conventions on top of them (call sites, standard metric names, timers, monitored actions, log helpers, `LogContext` scopes). `AddCoreTelemetry()` and `ModuleTelemetryBase` for registration. |
| `Anarchy.Toolkit.Infrastructure.CorrelationId` | `CorrelationContext`, the `UseCorrelationId()` middleware and `CorrelationContext.BeginScope(...)` for non-HTTP entry points. Provider-neutral: no Serilog dependency. |
| `Anarchy.Toolkit.Bootstrap` | `ModuleTelemetry`, which registers telemetry, the correlation context and `IApplicationContext`; `ModuleLibConfiguration` applies it with the settings. |
| `Anarchy.Toolkit.Infrastructure.Telemetry.Serilog` | Optional. Serilog as one more logging provider, a console default for tools, a correlation enricher, a structured-exception enricher and opt-in log-based metrics. |
| `Anarchy.Toolkit.Infrastructure.Telemetry.StatsD` | Optional. DogStatsD recorder with application-supplied client configuration. |
| `Anarchy.Toolkit.Infrastructure.Messaging.Aws` | `InboundMessage.BeginCorrelationScope(logger)`: the entry point for consumers of mapped SQS messages. |
| `Anarchy.Toolkit.Bootstrap.Aws`, `Anarchy.Toolkit.Runtime.Web.Aws` | Optional. `IAmazonRequestContext` (registered by `ModuleAwsRequestContext`) holds the AWS request and X-Ray trace IDs; `UseAmazonTraceId()` reads the `X-Amzn-Trace-Id` header, echoes it on the response and adds it to the log scope. The Lambda entry point `AwsWebAppEntryPointBase` applies both. |
| `Anarchy.Toolkit.Infrastructure.Messaging.Kafka` | Kafka publisher logs and records publish duration/count through `AppTelemetry`; Kafka inbound mapping does not start a correlation scope. |
| `Anarchy.Toolkit.Testing` | `TestTelemetry`: an `AppTelemetry` whose logs and metrics are captured in memory, for tests. |

Which of these to install is summarized in [Which package do I need?](../packages/README.md#which-package-do-i-need).

## Start here

Install `Anarchy.Toolkit.Core.Telemetry` (the host packages `Bootstrap`, `Runtime.Web` and `Runtime.Workers` already bring it), register it once and inject `AppTelemetry`:

```csharp
services.AddCoreTelemetry();
```

```csharp
public sealed class OrderService(AppTelemetry telemetry)
{
    public Task ProcessAsync(Order order, CancellationToken cancellationToken) =>
        telemetry.MonitoredActionAsync(this.CalledFrom(), async () =>
        {
            telemetry.LogInformation(this.CalledFrom(), "Processing order {OrderId}", order.Id);
            await repository.SaveAsync(order, cancellationToken);
        }, cancellationToken);
}
```

Applications that use `ModuleLibConfiguration` (every scaffolded host) get this registration, plus the correlation context, from `ModuleTelemetry`; they do not call `AddCoreTelemetry()` themselves.

Toolkit packages (database policies, HTTP repositories, workers, the event pipeline, the web middleware) take the same registered `AppTelemetry`, so their logs and metrics land in the same pipeline as yours.

## Call sites

`AppTelemetry` attaches the calling class and method to every log line and metric, so call sites carry the context:

```csharp
var caller = this.CalledFrom();

telemetry.LogInformation(caller, "Processing user {UserId}", userId);
telemetry.IncrementCounter(caller, MetricSuffixes.ExecutionCount, 1, new("success", true));
```

If `this.CalledFrom()` is not available (for example in a static method), build the call site explicitly:

```csharp
var caller = new CallSite("UserMapper", "Map");
telemetry.LogWarning(caller, "Falling back to default role for {UserId}", userId);
```

The log line is prefixed `[UserMapper → Map]`; the metric is named `user_mapper.map.<suffix>`. How to word messages, name metrics and choose tags is in the [Observability convention](../conventions/observability.md).

## Where the telemetry goes

| Signal | API | Reaches |
|---|---|---|
| Logs | `ICoreTelemetry.Logger`, an `ILogger` created from the application's `ILoggerFactory` | Every logging provider registered with `AddLogging(...)` |
| Metrics | `IMetricRecorder`, by default recording on the `Anarchy.Toolkit.Telemetry` meter of the application's `IMeterFactory` | Anything that listens to that meter, such as OpenTelemetry |
| Traces | The current `Activity` (ASP.NET Core and your own instrumentation), tagged with the correlation IDs | Whatever exports activities |

The toolkit's logger category and meter share one name, exposed as `CoreTelemetry.InstrumentationName` (`Anarchy.Toolkit.Telemetry`). Durations are recorded in seconds.

### A failing metric sink never breaks business flow

`AppTelemetry` catches whatever the `IMetricRecorder` throws, logs one warning per failed call (`Failed to record the metric {MetricName}`) and returns; if the logger fails too, the failure is discarded. This covers counters, gauges, histograms, durations, timers and `MonitoredActionAsync`, so a metric recorded in a `finally` block never replaces the exception in flight. It also means that a mistake such as using one metric name for two instrument kinds shows up as a warning, not as an exception. Calls made directly on `AppTelemetry.Metrics` or an injected `IMetricRecorder` are not protected.

### Registration, precedence and ownership

`AddCoreTelemetry()` registers `IMetricRecorder`, `ICoreTelemetry` and `AppTelemetry` with `TryAdd`, then calls `AddLogging()` and `AddMetrics()`, which only fill in what is missing:

- **Seams.** `ICoreTelemetry`, its `IMetricRecorder` and the application's `ILoggerProvider`s are what you replace or decorate. `AppTelemetry` is a sealed, concrete convenience over `ICoreTelemetry`: inject it and call it with a `CallSite`, but do not subclass, wrap or re-register it; replace what it delegates to instead.
- **Precedence.** A registration made before `AddCoreTelemetry()` is kept. One made after it wins, because the container resolves the last registration; `services.Replace(...)` makes that explicit.
- **Providers.** The default adds no sink. Logs go wherever the application's logging providers send them.
- **Ownership.** The toolkit types never dispose what they are given. Instances you register stay yours; the default logger and meter belong to their factories, which the container disposes.

Console tools and tests that do not use DI build the same thing directly: `AppTelemetry.Create(loggerFactory, meterFactory)`. `AppTelemetry.Null` discards everything.

## Sending telemetry to a backend

### OpenTelemetry and OTLP (preferred)

[OpenTelemetry .NET](https://opentelemetry.io/docs/languages/dotnet/) collects the toolkit's meter and exports it with the [OTLP](https://opentelemetry.io/docs/specs/otlp/) protocol, which Datadog, New Relic, Grafana, the OpenTelemetry Collector and most other backends accept. With the `OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Exporter.OpenTelemetryProtocol` packages:

```csharp
services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("orders-api"))
    .WithMetrics(metrics => metrics
        .AddMeter(CoreTelemetry.InstrumentationName)
        .AddOtlpExporter())
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()          // OpenTelemetry.Instrumentation.AspNetCore
        .AddOtlpExporter())
    .WithLogging(logging => logging.AddOtlpExporter());

services.Configure<OpenTelemetryLoggerOptions>(options => options.IncludeScopes = true); // correlation IDs
services.AddCoreTelemetry();
```

No toolkit-specific exporter or recorder is involved: the default `MeterMetricRecorder` creates each instrument once and OpenTelemetry reads it. `IncludeScopes` is what carries the [correlation scope](#correlation-ids) into exported logs.

The exporter reads the standard `OTEL_EXPORTER_OTLP_*` environment variables, so the destination is configuration, not code:

| Variable | Purpose |
|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Where to send telemetry |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` or `http/protobuf` |
| `OTEL_EXPORTER_OTLP_HEADERS` | Authentication, as `key=value` pairs |
| `OTEL_EXPORTER_OTLP_METRICS_TEMPORALITY_PREFERENCE` | `cumulative` (default), `delta` or `lowmemory` |
| `OTEL_SERVICE_NAME` | The service name |

### Datadog and New Relic

Both vendors ingest OTLP, so the setup is configuration only: no vendor package and no vendor-specific API in your code. The toolkit's own test exports metrics to a local OTLP HTTP receiver; it does **not** verify delivery to either vendor, so check the result in your account.

| | Datadog | New Relic |
|---|---|---|
| Destination | The [Datadog Agent with OTLP ingestion enabled](https://docs.datadoghq.com/opentelemetry/setup/otlp_ingest_in_the_agent/) (usually `http://localhost:4318` or `:4317`), or the [direct metrics endpoint](https://docs.datadoghq.com/opentelemetry/setup/otlp_ingest/metrics/) | The [New Relic OTLP endpoint](https://docs.newrelic.com/docs/opentelemetry/best-practices/opentelemetry-otlp/) for your region |
| Authentication | The Agent holds the API key; the direct endpoint takes it in a header | Your license key in an `api-key` header |
| Protocol | The Agent accepts gRPC and HTTP; the direct endpoint requires HTTP | `http/protobuf` or gRPC |
| Temporality | Direct endpoint requires `delta` | `delta` recommended |

```bash
# Example for New Relic: take the endpoint and header from your account's documentation.
export OTEL_EXPORTER_OTLP_ENDPOINT="<your region's OTLP endpoint>"
export OTEL_EXPORTER_OTLP_HEADERS="api-key=<license key>"
export OTEL_EXPORTER_OTLP_METRICS_TEMPORALITY_PREFERENCE=delta
```

Keep keys out of source control: they belong in the host's secret store or environment, like any other secret (see [Bootstrap](../packages/Bootstrap/README.md)).

### DogStatsD (optional)

When a DogStatsD-compatible receiver is required instead of OTLP, `Infrastructure.Telemetry.StatsD` supplies
`AddStatsDTelemetry` and `ModuleStatsDTelemetry`. The composition root supplies a `StatsdClient.StatsdConfig` with
its own endpoint, prefix and tags. Histograms and durations use DogStatsD histograms, or distributions when enabled
(`StatsDTelemetryOptions.UseDistributions`); durations are in seconds unless `DurationUnit` is `Milliseconds`. This replaces the toolkit's standard meter recorder, not the logging pipeline. See the
[package README](../packages/Infrastructure.Telemetry.StatsD/README.md) for protocol compatibility, ownership and
serverless flushing.

### Notable events

The toolkit has no title/text "event" API. A notable occurrence is a **structured log event with a stable `EventId`** and, when the count matters, a **counter**:

```csharp
telemetry.Log(LogLevel.Warning, caller, new EventId(4001, "order.payment_declined"), exception,
    "Payment declined for order {OrderId}", order.Id);
telemetry.IncrementCounter(caller, "payment_declined", 1, new("reason", "declined"));
```

To see them as Datadog Events or New Relic custom events, forward them from the logging pipeline: add a logging provider or OpenTelemetry log exporter that maps the `EventId` to the vendor's event, or decorate the registered `IMetricRecorder`. That mapping lives in your configuration, not in the toolkit.

### Serilog (optional)

Applications already on [Serilog](https://serilog.net/) keep it. `Anarchy.Toolkit.Infrastructure.Telemetry.Serilog` registers it as one more Microsoft logging provider, so toolkit logs reach the sinks you configured; instrumentation code does not change:

```csharp
services.AddSerilogTelemetry(config => config
    .Enrich.WithStructuredExceptionContext()
    .WriteTo.Console());                    // the container owns and flushes this logger

services.AddSerilogTelemetry(existingLogger);   // or an application-owned logger, never disposed here
```

Registration does not clear other providers, registers a given logger once, and ends with `AddCoreTelemetry()`, so existing telemetry registrations are kept. Command-line tools that own their output can call `AddSerilogConsoleTelemetry()` for a readable console logger, added only when no provider is registered. Libraries never add it. `AddTelemetryLogMetrics()` additionally writes each metric as a log event through the same pipeline, for backends that derive metrics from logs; metrics otherwise use the standard .NET pipeline and Serilog has no part in them.

Swapping Serilog for another provider (or back) changes only the composition root.

### Your company's setup

Put the organization's logging and metrics in one `ModuleTelemetryBase`, in your own library, and pass it to `ModuleTelemetry` (which `ModuleLibConfiguration` applies):

```csharp
public sealed class AcmeTelemetryModule : ModuleTelemetryBase
{
    protected override void RegisterCoreTelemetry(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddLogging(logging => logging.AddJsonConsole(options => options.IncludeScopes = true));
        services.AddSingleton<IMetricRecorder, AcmeMetricRecorder>();   // optional: a recorder of your own
    }
}

services.UseModule(
    new ModuleLibConfiguration<ModuleAppSettings, AppSettings>(
        new ModuleTelemetry(new AcmeTelemetryModule(), config => new CorrelationIdOptions { CorrelationIdHeaderName = "X-Request-Id" })),
    configuration,
    environment);
```

The base calls `RegisterCoreTelemetry` first, then `AddCoreTelemetry()`, which keeps what you registered and fills in the rest. See [Bringing your company stack](bringing-your-company-stack.md).

An `IMetricRecorder` is four methods: counter, gauge, histogram and duration. It takes the metric name verbatim; only `AppTelemetry` builds `{class}.{method}.{suffix}` from a `CallSite`, and there is no prefix or constant-tag option. `RecordHistogram` records the value it is given, in whatever unit the caller chose; `RecordDuration`, `StartTimer` and `MonitoredActionAsync` record seconds with the default recorder. There is no timer instrument. Implement a recorder only when the standard meter is not enough; to add a prefix, constant tags or a unit conversion, decorate the active recorder.

#### Decorating the recorder

A decorator wraps the `IMetricRecorder` registered before it. When it wraps a recorder that buffers (the StatsD recorder implements `IFlushableMetricRecorder`), it must implement `IFlushableMetricRecorder` too and forward `FlushAsync`, otherwise a flush through `AppTelemetry.Metrics` never reaches the buffer:

```csharp
public sealed class AcmeMetricRecorder(IMetricRecorder inner) : IMetricRecorder, IFlushableMetricRecorder
{
    private static readonly KeyValuePair<string, object?> Team = new("team", "orders");

    public void IncrementCounter(string name, long amount = 1, params KeyValuePair<string, object?>[] tags) =>
        inner.IncrementCounter($"acme.{name}", amount, [.. tags, Team]);
    public void RecordGauge(string name, double value, params KeyValuePair<string, object?>[] tags) =>
        inner.RecordGauge($"acme.{name}", value, [.. tags, Team]);
    public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags) =>
        inner.RecordHistogram($"acme.{name}", value, [.. tags, Team]);
    public void RecordDuration(string name, TimeSpan duration, params KeyValuePair<string, object?>[] tags) =>
        inner.RecordDuration($"acme.{name}", duration, [.. tags, Team]);

    public Task FlushAsync(CancellationToken? cancellationToken = null) =>
        inner is IFlushableMetricRecorder flushable ? flushable.FlushAsync(cancellationToken) : Task.CompletedTask;
}
```

`AddStatsDTelemetry` adds its recorder with a plain `Add`: it is the one deliberate replacement of the recorder, and a decorator registered before it would be bypassed. So the rule is: **call `AddStatsDTelemetry` once per application, in your company telemetry module, and register the decorator right after it in the same module**. No toolkit module applied by default calls it (`ModuleTelemetry` only `TryAdd`s the meter recorder), so nothing registered later replaces the decorator:

```csharp
protected override void RegisterCoreTelemetry(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
{
    services.AddStatsDTelemetry(new StatsdConfig { StatsdServerName = "localhost", StatsdPort = 8125 });
    var previous = services.Last(descriptor => descriptor.ServiceType == typeof(IMetricRecorder));
    services.Remove(previous);
    services.AddSingleton<IMetricRecorder>(provider =>
        new AcmeMetricRecorder((IMetricRecorder)previous.ImplementationFactory!(provider)));
}
```

The toolkit's Lambda entry points flush after every invocation and its hosts when they stop, through `services.FlushMetricsAsync()`. Call that yourself before any other short-lived process exits (see the [StatsD README](../packages/Infrastructure.Telemetry.StatsD/README.md)). The provider also flushes when the container is disposed.

## Metrics the toolkit emits

Every name below is built by `AppTelemetry` from the call site (`{class}.{method}.{suffix}`, snake case, where the class is the runtime type, so your derived class when you derive from a toolkit base); durations are histograms in seconds with the default recorder.

| Source | Metric | Tags |
|---|---|---|
| Database policies (`Infrastructure.Persistence.Db.*`) | `<policy_class>.execute_async.execution_time`, for example `postgres_resilience_db_policy.execute_async.execution_time` | `success`, `operation_name` (see [Database metrics](database-providers.md#database-metrics)) |
| Database policies, callback only | `<policy_class>.execute_async.query_time` | `success`, `operation_name`, `pool` |
| Database retries | `db_async_retry_policy_builder.on_retry.retry` (one name for every provider) | `attempt` (1 to 5; 5 also counts later attempts), `pool` |
| Database connection pools | `<pool_class>.connect_async.connect`, for example `postgres_connection_pool.connect_async.connect` | `source` (`pooled`, `reopened`, `new`), `success`, `pool` |
| Database connection pools | `<pool_class>.release_async.release` | `result` (`returned`, `disposed`), `pool` |
| HTTP repositories (`HttpRepositoryBase`) | `<repository_class>.<method>.execution_time` and `.execution_count`, per call through `MonitoredActionAsync` | `success` (and `cancelled` when the caller cancelled); a non-success HTTP status still counts as `success=true` |
| Web requests (`LoggingMiddleware`) | `logging_middleware.invoke_async.execution_time` | `success` (2xx), `status_code`, `controller`, `controller_action`, `request_method` (a standard method or `OTHER`), `cold_start` (`true` for the first request to each action) |
| Web requests, cold only (`LoggingMiddleware`) | `logging_middleware.invoke_async.jit_time` | `controller`, `controller_action` |
| Health endpoints (web hosts) | `health_endpoints_middleware.invoke_async.execution_time` | `success` |
| Workers (`MonitoredWorkerBase`) | `<worker_class>.loop_interval_async.health.ping` per iteration; `failed` and `failed.action` counters, named after the failing call site | `success` |
| Heartbeat (`AddHeartbeat`) | `heartbeat_worker.run_iteration_async.heartbeat` | `success` |
| Lambda job heartbeat (`LambdaJobEntryPointBase`, when the heartbeat is registered) | `lambda_job_entry_point.invoke_async.heartbeat` | `phase` (`start`, `end`), `success` |
| SNS and SQS publishers | `<publisher_class>.<method>.execution_time` and `.execution_count` (counting published or failed messages), also per batch chunk | `success` |
| Kafka publisher | `kafka_message_broker_publisher.<method>.execution_time` and `.execution_count` | `success` |
| Domain events (`DomainEventProcessorBase`) | `<processor_class>.<method>.no_handlers` and `.empty_state_after_handler_bus` | `success` |
| Snapshot caches (`Infrastructure.Caching`) | `hybrid_snapshot_cache.get_async.hit` / `.miss`, `hybrid_snapshot_cache.set_async.write` | `type` (the cached type's name) |

The database `pool` tag is `writer` or `reader`, and absent for a pool or policy created without a key.

Assert on them in tests with `TestTelemetry` rather than relying on this table for exact class names, which follow your own types where you derive from a toolkit base.

## Correlation IDs

A correlation ID ties together the log lines and traces of one request; an attempt ID separates retries of it. They are provider-neutral and use two standard mechanisms:

- **A logging scope.** `ILogger.BeginScope` with the configured property names (`CorrelationId` and `AttemptId` by default). Every logging provider that supports scopes attaches them to the events written while the scope is open: the Microsoft console with `IncludeScopes`, Serilog, OpenTelemetry with `IncludeScopes`. It flows across `await`.
- **Activity tags.** The same values are set as tags on `Activity.Current`, so traces exported with OpenTelemetry carry them. They are tags, not baggage: baggage would implicitly propagate the values to downstream services, which this package does not do.

`CorrelationContext` also keeps the values in async-local storage, for code that needs to read or forward them.

| Entry point | How |
|---|---|
| HTTP request | `app.UseCorrelationId()` early in the pipeline (installed with the toolkit's web startups). Headers default to `X-Correlation-Id` and `X-Attempt-Id`; a missing header is generated unless the options say to ignore or reject it. |
| Worker iteration | `ResilientWorkerBase` opens a scope per iteration with a new correlation ID and attempt ID. Work that carries its own IDs opens `BeginCorrelationScope(correlationId, attemptId)` around its processing. |
| AWS X-Ray trace | `app.UseAmazonTraceId()` (`Runtime.Web.Aws`) before `UseToolkitCommonMiddlewares` in a container behind an AWS load balancer; `AwsWebAppEntryPointBase` adds it for Lambda APIs. The trace ID is logged as `X-Amzn-Trace-Id`. |
| Any other entry point | `using (CorrelationContext.BeginScope(logger, correlationId, attemptId)) { ... }` |
| SQS message | `using (message.BeginCorrelationScope(logger)) { ... }` on the `InboundMessage` returned by `InboundMessageMapper.FromSqs(...)`. |

The AWS package maps inbound messages but ships no consumer loop: `BeginCorrelationScope` is the entry point your handler calls around each message. It reads the IDs from the message's string attributes: pass the registered `CorrelationIdOptions` to use its attribute names and aliases (the name first, then each alias; the first non-empty value wins), or pass names yourself. A missing attribute falls back to the current context, then to a new ID; it never throws. Your own message pipelines call `CorrelationContext.BeginScopeFromAttributes(logger, attributes, options)`.

### Propagating IDs on outgoing calls

Nothing is forwarded until you opt in:

- **HTTP.** `services.AddHttpClient("orders").AddCorrelationId()` adds `CorrelationIdHandler`, which writes the ambient IDs with the configured header names. Empty values and headers the request already has are left alone. `OutgoingAttemptId` is `Forward` (the ambient attempt ID) by default, or `NewPerCall` (a new attempt ID on every send); place the handler inside a retry handler to get a new attempt ID per retry. See [Infrastructure.Http](../packages/Infrastructure.Http/README.md#client-configuration-and-handler-order) for the handler order.
- **Messages.** `AddCorrelationMessageEnricher()` (in `Infrastructure.CorrelationId`) registers the opt-in `CorrelationMessageEnricher`, an `IOutboundMessageEnricher` that the SNS, SQS and Kafka publishers run on each message. It writes the IDs to the attribute names below and keeps attributes the caller already set. The correlation package depends only on `Core.Messaging.Abstractions`, not a broker implementation.

### Options

`CorrelationIdOptions` holds three separately settable contracts, plus the behaviors:

| Contract | Properties | Defaults |
|---|---|---|
| HTTP headers | `CorrelationIdHeaderName`, `AttemptIdHeaderName` | `X-Correlation-Id`, `X-Attempt-Id` |
| Log scope properties and `Activity` tags | `CorrelationIdPropertyName`, `AttemptIdPropertyName` | `CorrelationId`, `AttemptId` |
| Message attributes | `CorrelationIdAttributeName`, `AttemptIdAttributeName`; inbound only: `CorrelationIdAttributeAliases`, `AttemptIdAttributeAliases` | `CorrelationId`, `AttemptId`; no aliases |
| Behaviors | `Behavior` (missing incoming header: `GenerateValues`, `IgnoreIfMissing`, `ThrowIfMissing`), `OutgoingAttemptId` (`Forward`, `NewPerCall`) | `GenerateValues`, `Forward` |

Set them through `ModuleCorrelationId` or the factory of `ModuleTelemetry` (`config => new CorrelationIdOptions { ... }`), or `AddCorrelationId(options)`. Passing options or a factory that returns options replaces earlier ones; `AddCorrelationId()` and the modules without a factory keep options registered earlier and only add defaults when there are none; `AddCorrelationId(Action<IServiceCollection>)` leaves registration to your delegate. So a company module can set the names before the default `ModuleTelemetry` runs. The middleware, the scopes, the `Activity` tags, the HTTP handler and the message enricher all use these names; Serilog's `Enrich.WithCorrelationId(...)` takes the property names as arguments, so pass the same ones. No custom enricher is needed. Coordinate header and attribute names with upstream and downstream services.

### With Serilog

A Serilog provider already receives the scope properties, so nothing more is needed. For events written outside such a scope, `Enrich.WithCorrelationId()` (in `Infrastructure.Telemetry.Serilog`) reads `CorrelationContext` and adds each property only when the event does not already have it, so it never duplicates the scope's properties. Its property names must match the ones the scopes use. `AddSerilogTelemetry(Action<LoggerConfiguration>)`, or a `Serilog.ILogger` you build yourself, takes any further enrichers and sinks.

## Testing telemetry

`TestCaseBase.FixtureTelemetry` is a `TestTelemetry`: an `AppTelemetry` whose logs (with their properties and scopes) and metrics are captured in memory, so they can be asserted when telemetry *is* the behavior under test:

```csharp
var sut = new UserService(FixtureTelemetry.Telemetry);

await sut.CreateAsync(user, TestContext.Current.CancellationToken);

FixtureTelemetry.Logs.Should().Contain(log => log.Message.Contains("Created user"));
FixtureTelemetry.Metrics.CounterTotal("user_service.create_async.execution_count").Should().Be(1);
```

Each recorded metric keeps its full tag set. `Series(name, tags)` returns the records that carry all the given tags, which proves that the tags occur together on one record rather than on two different ones:

```csharp
FixtureTelemetry.Metrics
    .Series("user_service.create_async.execution_count", new("success", true), new("region", "eu"))
    .Should().ContainSingle();
```

To prove that code survives a failing metric sink, give it a `ThrowingMetricRecorder`, which throws on every operation or only on the `MetricKind`s passed to it:

```csharp
var telemetry = new AppTelemetry(new CoreTelemetry(FixtureTelemetry.Core.Logger, new ThrowingMetricRecorder()));
```

`services.AddTestTelemetry(FixtureTelemetry)` routes a container's telemetry to the same capture. Avoid asserting incidental logs or metrics in ordinary business-rule tests; assert the business result first. See [Testing Conventions](../conventions/testing.md).
