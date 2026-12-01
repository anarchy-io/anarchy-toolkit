---
name: anarchy-compose
description: "Composing an Anarchy Toolkit application at runtime: writing an IDependencyInjectionModule and applying it with UseModule, validated settings with ModuleAppSettingsBase, health reports on HealthCheckBase, background workers on MonitoredWorkerBase, registering telemetry (AppTelemetry, OpenTelemetry/OTLP, optional Serilog, correlation scopes) and plugging in a backend, and testing a module in isolation. Use it when adding DI registrations, settings, health checks, workers or telemetry."
---

# Runtime composition

How an application built on the toolkit wires itself up. The package READMEs (in the NuGet cache,
`~/.nuget/packages/anarchy.toolkit.<package>/<version>/README.md`), the architecture guide
(https://anarchy-io.github.io/anarchy-toolkit/guides/architecture/) and the `anarchy-conventions` skill
(dependency injection, observability) are the reference; this skill is the recipe.

## When to use

- Registering services for a feature or an adapter in a module.
- Adding settings that must be validated when the application starts.
- Adding a health check for a dependency, or a background worker.
- Instrumenting code with logs and metrics, or choosing where they are sent.

## Modules

One `IDependencyInjectionModule` (`Anarchy.Toolkit.Core.Composition.Module`) per feature or adapter, in
`DependencyInjection/Module/Module<Name>.cs` of the lowest layer that holds everything it registers (usually
`Bootstrap`):

```csharp
public sealed class ModuleCarrierClient(Func<IConfiguration, CarrierClientSettings> settings) : IDependencyInjectionModule
{
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment)
    {
        var options = settings(configuration);
        services.AddSingleton(options);
        services.AddHttpClient<ICarrierClient, CarrierClient>(client => client.BaseAddress = options.BaseAddress);
        return services;
    }
}
```

The composition root applies it: `services.UseModule(new ModuleCarrierClient(...), configuration, environment)`
(`using Anarchy.Toolkit.Core;`), or `UseModule<T>` for a
parameterless module. Rules:

1. **No hard-coded configuration.** A module never reads a section name or assumes the settings type: options come in
   through the constructor, usually as a `Func<IConfiguration, TOptions>`, so the composition root owns where they
   live. This keeps modules reusable and testable with any configuration.
2. **Modules wrap extensions.** If an `Add*` extension exists, the module calls it, so the same registrations are also
   available without a module.

**Where options come from.** The composition root passes the read as a lambda, for example
`new ModuleCarrierClient(c => c.Get<AppSettings>()!.CarrierClient)` from the validated `AppSettings`, or
`c => c.GetRequired<CarrierClientSettings>("CarrierClient")` straight from configuration. The section name lives in
one place, and a missing section fails at startup.

**Overriding a toolkit registration.** Toolkit modules and `Add*` extensions use `TryAdd` (`TryAddKeyed*` for keyed
services, `TryAddEnumerable` for health checks, message enrichers and logging providers), so the first registration
wins: register your implementation **before** the toolkit module, or `services.Replace(...)` **after** it. The startup
bases apply the settings module (once), then your `ConfigureWebCustomServices`/`ConfigureJobCustomServices` hook, and
only then the runtime defaults (`CorrelationIdOptions`, `IHttpContextAccessor`, `ICachedSecretManagementService`,
`TimeProvider`) with `TryAdd`, so the hook wins. Exceptions: options you pass to a module are applied with `Replace`;
`CorrelationIdOptions` are replaced only when options or a factory are passed (`AddCorrelationId()` and modules without
a factory keep earlier ones); `AddStatsDTelemetry` adds its `IMetricRecorder` with a plain `Add`. AWS clients
(`IAmazonSQS`, `IAmazonSimpleNotificationService`, `IAmazonKeyManagementService`, `IAmazonSecretsManager`) are `TryAdd`,
so pre-register one to set its region or service URL. Details: `docs/portal/conventions/dependency-injection.md`.

**Environments and host hooks.** `IsLocal()`/`IsRemote()` (`Anarchy.Toolkit.Bootstrap`): only `Development` and
`Local` are local by default; any other name, including unknown ones, is remote (token validation, remote secrets, SSM,
no developer page). To add a local name, call `AppEnvironments.Configure(options)` (or `Attach(environment, options)`
for one host) in the entry point's host-builder hook, never in a module: the first classification freezes the options.
Hooks: `ConfigureHostBuilder(IHostBuilder)` on job, worker and Lambda job entry points, `ConfigureWebHostBuilder` on the
Lambda API entry point, and the `configureWebHostBuilder`/`configureWebApplicationBuilder` arguments of
`WebAppEntryPoint.RunWebHost`/`RunContainerWebHost`. Every entry point registers `IAppHostContext` (`HostKind`) so a
shared startup can branch per host (`services.FindAppHostContext()`).

## Settings

One `AppSettings` class implementing `IAppSettings` (`Anarchy.Toolkit.Bootstrap`), with DataAnnotations on its
properties, and a `ModuleAppSettings : ModuleAppSettingsBase<AppSettings>`. It binds the root configuration, validates
on start (`ValidateDataAnnotations`, `ValidateOnStart`), and registers `AppSettings`, `IOptions<AppSettings>` and
`IAppSettings`; override `RegisterAdditionalTypesForSettings` to expose capability interfaces (`IAwsAppSettings`,
`IPostgresAppSettings`, ...). `ValidateDataAnnotations` does not recurse into nested settings objects: validate them
from `AppSettings` (implement `IValidatableObject` and run `Validator.TryValidateObject` on each). `ModuleLibConfiguration<ModuleAppSettings, AppSettings>` registers the settings module, telemetry
and secrets in one go; hosts build the container with `DiFactory<ModuleAppSettings, AppSettings>`.

## Health reports

One class per dependency, deriving `HealthCheckBase` (`Anarchy.Toolkit.Core.Health`): set `Name` (meaningful
to whoever supports the service) and implement `CheckAsync` (return to pass, throw to fail; timing and failures are
handled). `IHealthCheck` is the toolkit's own interface (`Anarchy.Toolkit.Core.Health.Checks`), not Microsoft's.
Register each with `services.AddHealthCheck<T>()` (scoped, they add up, resolved from a new scope per request);
persistence packages ship their own (`ModulePostgresHealthReport`), and `AddMicrosoftHealthCheck<T>(name)` adapts a
Microsoft `IHealthCheck` (open-source Redis, DynamoDB checks). Every web host (plain, container, Lambda) serves
`/health/instance`, `/health/services` (500 when a check fails) and `/health/status`, anonymously. Workers serve them
with `AddServiceHealthCheckWorker(assembly)` from a second, self-hosted host (default), or in the worker's own host
with `hostBuilder.UseInProcessApplicationHealth(assembly, port)` (opt-in, better for containers). Change the paths with
`AddToolkitHealthEndpoints(o => ...)` (`HealthEndpointOptions`) and the bodies or status codes with your own
`IHealthResponseWriter` registered first; `ExposeDetails` (on locally, off remotely) only hides exception text.

## Workers

Derive `MonitoredWorkerBase(telemetry, recurringIntervalInSeconds, delayedIntervalInSeconds)`
(`Anarchy.Toolkit.Runtime.Workers`) and implement `RunIterationAsync`: return `true` when it did work (next run after
the recurring interval) or `false` when idle (after the delayed one). Start, stop, failures and a `health.ping` metric
per iteration are recorded; an exception ends the loop and is logged as fatal without stopping the host, unless you
pass `WorkerFailurePolicy.StopHost` or `Rethrow`. `ResilientWorkerBase` takes `ResilientWorkerOptions`
(`MaxRetryAttempts`, `MaxRetryDelay`, `FailurePolicy`, `AttemptTimeout`). Register it with
`services.AddHostedService<TWorker>()` in a module. `services.AddHeartbeat()` (or `ModuleHeartbeat`) adds an opt-in
heartbeat metric (`heartbeat_worker.run_iteration_async.heartbeat`); Lambda jobs then beat per invocation.

## Telemetry

Everything logs and measures through `AppTelemetry` (`Anarchy.Toolkit.Core.Telemetry`), which sits on the standard
Microsoft `ILogger` and .NET metrics. The application's providers and exporters decide where telemetry goes.

**Register.** `ModuleLibConfiguration` registers it through `ModuleTelemetry`; elsewhere call `services.AddCoreTelemetry()`.
It uses `TryAdd`: what the application registered first is kept, anything registered later wins, and the toolkit never
disposes instances it was given. To register the application's logging and metrics once, derive a module:

```csharp
public sealed class AcmeTelemetryModule : ModuleTelemetryBase
{
    protected override void RegisterCoreTelemetry(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddLogging(logging => logging.AddJsonConsole(o => o.IncludeScopes = true));
        services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddMeter(CoreTelemetry.InstrumentationName).AddOtlpExporter())
            .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation().AddOtlpExporter());
    }
}
// new ModuleLibConfiguration<ModuleAppSettings, AppSettings>(new ModuleTelemetry(new AcmeTelemetryModule()))
```

**Backends.** OTLP is the preferred path: the exporter reads `OTEL_EXPORTER_OTLP_ENDPOINT`, `_HEADERS`, `_PROTOCOL` and
`OTEL_EXPORTER_OTLP_METRICS_TEMPORALITY_PREFERENCE`. Datadog and New Relic ingest OTLP, so they are configuration only,
never a vendor API in code. Serilog is optional: `services.AddSerilogTelemetry(config => config.WriteTo...)` from
`Infrastructure.Telemetry.Serilog` adds it as a logging provider without changing instrumentation code.

**Seams.** `ICoreTelemetry`, `IMetricRecorder` and the `ILoggerProvider`s are what you replace or decorate.
`AppTelemetry` is sealed, a convenience over `ICoreTelemetry`: never subclass, wrap or re-register it. `IMetricRecorder`
takes names verbatim (only `AppTelemetry` builds `{class}.{method}.{suffix}`); there is no prefix or tag option, so
decorate it. With DogStatsD: call `AddStatsDTelemetry` once, in the company telemetry module, and register the
decorator right after it (it replaces the recorder registered before it; no default toolkit module calls it). A
decorator must also implement and forward `IFlushableMetricRecorder`. Nothing flushes automatically: flush
`AppTelemetry.Metrics` at the end of a Lambda invocation when it implements `IFlushableMetricRecorder`.

**Instrument.** Inject `AppTelemetry`, take the call site once (`var caller = this.CalledFrom();`) and log or count
through it: `telemetry.LogInformation(caller, "...{OrderId}", id)`,
`telemetry.IncrementCounter(caller, MetricSuffixes.ExecutionCount, 1, new("success", true))`,
`telemetry.MonitoredActionAsync(caller, ...)`. Notable occurrences are a structured log with a stable `EventId` (and a
counter if the count matters); there is no vendor event API. Keep IDs in log properties, never in metric tags.

**Correlation.** `UseCorrelationId()` handles HTTP. Work outside a request opens a scope:
`using (CorrelationContext.BeginScope(logger, correlationId, attemptId))`, and for a mapped SQS message
`using (message.BeginCorrelationScope(logger))`. The AWS package ships no consumer loop, so the handler must call it.
The IDs travel as `ILogger` scope properties and activity tags (enable `IncludeScopes` on the console or OpenTelemetry
logger). Serilog's `Enrich.WithCorrelationId()` is only for events outside such a scope. Header, log property and
message attribute names are three separate `CorrelationIdOptions` contracts. Propagation is opt-in:
`services.AddHttpClient("x").AddCorrelationId()` for HTTP (inside a retry handler for a new attempt id per retry with
`OutgoingAttemptId = NewPerCall`), and `AddCorrelationMessageEnricher()` for SNS, SQS and Kafka publishers.

**Tests.** `TestCaseBase.FixtureTelemetry.Telemetry` is an `AppTelemetry` capturing logs and metrics in memory.

## Testing a module in isolation

```csharp
[Fact]
public void ModuleCarrierClient_RegistersTheClient()
{
    var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["CarrierClient:BaseAddress"] = "http://localhost:6001" })
        .Build();
    var services = new ServiceCollection()
        .UseModule(new ModuleCarrierClient(c => c.GetSection("CarrierClient").Get<CarrierClientSettings>()!),
                   configuration, Mock.Of<IHostEnvironment>());

    using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    provider.GetRequiredService<ICarrierClient>().Should().NotBeNull();
}
```

`ValidateOnBuild` catches missing registrations; for settings, also resolve `IOptions<AppSettings>.Value` with
invalid values and expect an `OptionsValidationException`.

## Composing the startup yourself

The startup bases and grouped extensions (`WebAppStartupBase`, `UseToolkitHostRestApi`, `DiFactory.AddSettings`/
`AddDefaults`, `AddToolkitAuthentication`, `WebAppEntryPoint`, `AppHostBuilder`, `AddToolkitSwagger`, the Lambda entry
points, `AddServiceHealthCheckWorker`) are conveniences: each calls public blocks in a fixed order. Prefer the bundle and
its hooks (`ConfigureWebCustomServices`, `ConfigureFrameworkServices`, `OnAfterRouting`, `OnBeforeEndpoints`,
`ConfigureHostBuilder`/`ConfigureWebHostBuilder`); when the order itself must change, call the blocks listed in the
composing-startup guide (https://anarchy-io.github.io/anarchy-toolkit/guides/composing-startup/) in that order. Read
`services.FindAppHostContext()?.Kind` for registrations only one host needs.

## Rules

- Put a module in the lowest layer that can hold its registrations; `make check_layering` must pass.
- One concern per change: moving registrations into modules must not change behaviour or the contract.
- Before finishing: `make compile test_unit lint check_layering`.
