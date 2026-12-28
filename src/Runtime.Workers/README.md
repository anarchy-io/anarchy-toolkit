# Anarchy.Toolkit.Runtime.Workers

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Background-worker primitives and a self-hosted health API for worker processes.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Workers
```

- Derive from `WorkerBase`, `MonitoredWorkerBase` or `ResilientWorkerBase`; `HeartbeatWorker` provides a heartbeat.
- `ResilientWorkerBase` gives every iteration a new correlation id and every attempt a new attempt id, through `CorrelationContext.BeginScope`: they reach every logging provider as scope properties and the current activity as tags. Work that carries its own ids (a consumed message) opens `BeginCorrelationScope(correlationId, attemptId)` around its processing.
- Register the health worker with `AddServiceHealthCheckWorker(assembly)` to serve `/health/instance`, `/health/services` and `/health/status` from a self-hosted second host (the default), or serve them from the application's own host with `UseInProcessApplicationHealth(assembly, port)` (opt-in).
- **Building blocks.** `AddApplicationHealthEndpoints(assembly)` registers the build metadata and calls `AddApplicationHealthCore()` (endpoint defaults, `ApplicationInformation`, `ApplicationHealthApi`); `AddServiceHealthCheckWorker` and `AddInProcessApplicationHealth` add the host on top. See [Composing Your Own Startup](https://anarchy-io.github.io/anarchy-toolkit/guides/composing-startup.html).
- Only worker bases built with the `IServiceProvider` constructor overloads read `CorrelationIdOptions` from the container. Explicit options still win; without a registration these overloads use defaults. The legacy overloads do not read options from DI.
- Register service checks with `AddHealthCheck<T>()` (scoped `IHealthCheck` services); the services endpoint returns HTTP 500 when a check fails with the default writer.

## When to use it

Choose this package for a long-running process that needs hosted workers, operational heartbeat or HTTP health endpoints without building a full REST API. It complements `Runtime`, which provides the application host and entry-point conventions.

## How to use it

1. Implement a worker using the base that matches the required monitoring or resilience behavior, and register it with the host's `IServiceCollection` as a hosted service. Instrumented workers take the registered `AppTelemetry` (see `ModuleTelemetry` or `AddCoreTelemetry()`).
2. If health endpoints are required, call `services.AddServiceHealthCheckWorker(typeof(YourWorker).Assembly)` from startup. Register settings implementing `IWorkerHealthCheckAppSettings`, including the health service port, and make the listener reachable only as appropriate for your deployment.
3. Register the checks with `AddHealthCheck<T>()`, `AddMicrosoftHealthCheck<T>(name)` or a provider's health-report registration; without any, the report is empty and passes. Every request resolves them from a new scope. Embed build metadata in the supplied assembly if it should appear in status output.

### Health hosting: self-host or in-process

- **Self-host (default).** `AddServiceHealthCheckWorker(assembly)` starts a second, internal host (`Host.CreateDefaultBuilder`, Kestrel on `http://*:<WorkerHealthCheck.ServicePort>`, systemd integration) with its own logging configuration. Each request resolves the health API from a new scope of the worker's container. Suits systemd services.
- **In-process (opt-in).** `hostBuilder.UseInProcessApplicationHealth(assembly, port)` adds a Kestrel listener to the worker's own host: the endpoints share its DI container, configuration, logging and telemetry, and no `ServiceHealthCheckWorker` runs. Prefer it in containers (ECS). Inside an existing web pipeline, call `services.AddInProcessApplicationHealth(assembly)` and `app.UseApplicationHealthEndpoints()` instead.

Both read `HealthEndpointOptions` (paths, `ExposeDetails`) and the registered `IHealthResponseWriter`, as the web hosts do (see `Anarchy.Toolkit.Core.Health`). The endpoints are anonymous; expose the port only where your deployment needs it. With the default writer `/health/instance` answers `{"status":"healthy"}`. Details default to on locally and off remotely when `IHostEnvironment` is available; environment-less manual factories, including assembly and custom-metadata factories, expose details unless configured otherwise.

### Failure and retry policy

`MonitoredWorkerBase` records a fatal exception and ends the worker without stopping the host by default. Its policy overload accepts `WorkerFailurePolicy.StopHost` (pass the host's `IHostApplicationLifetime`) or `Rethrow` (the host's background-service exception behavior then applies). Prefer `StopHost` when the host has no purpose without that worker.

By default, any `OperationCanceledException` that reaches `MonitoredWorkerBase` ends the worker gracefully and bypasses the failure policy, even when the host is still running. This includes a `TaskCanceledException` from an `HttpClient` timeout. To count these exceptions as failures while the stopping token is still active, override this property in your worker:

```csharp
protected override bool TreatUnexpectedCancellationAsFailure => true;
```

The worker then logs the failure, increments `failed` and applies the selected policy, including `StopHost` or `Rethrow`. Cancellation during shutdown remains graceful. This override adds no retries: `ResilientWorkerBase` still retries its own attempt timeouts and lets other cancellation exceptions reach `MonitoredWorkerBase`.

The existing `ResilientWorkerBase` constructor retains unlimited retries, quadratic backoff capped at 120 seconds, and a 120-second per-attempt timeout. The options overload accepts `ResilientWorkerOptions`: `MaxRetryAttempts` counts retries after the initial attempt (zero disables retries), `MaxRetryDelay` caps the backoff, `FailurePolicy` handles exhausted retries, and `AttemptTimeout` defaults to null (off). A timed-out attempt is cancelled and recorded as a failure, then retried using the normal delay if retries remain. Pass the supplied token through the work: the timeout is cooperative and cannot interrupt code that ignores cancellation. Host shutdown cancels work and retry delays without retrying or stopping the host a second time.

### Heartbeat

The heartbeat is opt-in. `services.AddHeartbeat()` (or `UseModule(new ModuleHeartbeat())`) registers `HeartbeatWorker` once, however many times it is called, with `HeartbeatOptions` (`Interval` 30 seconds, `MetricSuffix` `heartbeat`). Pass `configuration => new HeartbeatOptions { ... }` to set them; the module reads no configuration section of its own. Each beat logs through `AppTelemetry` and increments `heartbeat_worker.run_iteration_async.heartbeat` tagged `success`. The `HeartbeatWorker(AppTelemetry, double)` constructor still works. Lambda jobs (`Anarchy.Toolkit.Runtime.Aws`) beat per invocation instead of on a timer. `anarchy-toolkit scaffold job` does not add the heartbeat; add the `AddHeartbeat()` line to the job's startup yourself.

The [sample worker startup](https://github.com/anarchy-io/anarchy-toolkit/blob/main/samples/Samples.Worker/Composition/SampleWorkerStartup.cs) demonstrates registering a heartbeat and a custom hosted worker.

See the [worker sample](https://github.com/anarchy-io/anarchy-toolkit/tree/main/samples/Samples.Worker) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Microsoft.Extensions.Hosting.Systemd](https://www.nuget.org/packages/Microsoft.Extensions.Hosting.Systemd) | The self-hosted health API enables systemd integration | No |
| [Polly](https://www.nuget.org/packages/Polly.Core) (`Polly.Core`) | Retries `ResilientWorkerBase` iterations | No |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
