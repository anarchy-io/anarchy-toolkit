# Dependency Injection

How services are registered: one `IDependencyInjectionModule` per concern, applied by the composition root with `UseModule`. The [Layered Architecture guide](https://anarchy-io.github.io/anarchy-toolkit/guides/architecture.html#dependency-injection-modules) lists the toolkit's own modules; the `anarchy-compose` agent skill walks through writing one.

> **Recommendation, not a requirement.** The packages work without following this convention. It is a rule only for code in the toolkit repository (see [Contributing](https://anarchy-io.github.io/anarchy-toolkit/contributing/)); applications can adopt it, adapt it or skip it. [Opting out or adapting](#opting-out-or-adapting) explains how.

## Why

- **The application owns its configuration.** Modules take their options from the caller, so the same package works with any section name, settings type or secret store. See [ADR 0003](../decisions/0003-dependency-injection-modules.md) and the [Pluggable value](../decisions/README.md#values).
- **Composable and testable.** A module is a unit you can register on an empty `ServiceCollection` in a test and resolve in isolation.
- **Settings fail early.** `ModuleAppSettingsBase<TAppSettings>` validates the settings with [DataAnnotations](https://learn.microsoft.com/dotnet/api/system.componentmodel.dataannotations) on start, instead of on the first request that reads them. See [ADR 0004](../decisions/0004-validated-app-settings.md).

## The rules

Modules follow two rules:


1. **No hard-coded configuration.** A module never assumes a section name or a settings type. Options come in through constructor parameters, usually as a `Func<IConfiguration, TOptions>` evaluated when the module registers its services:

   ```csharp
   services.UseModule(
       new ModulePostgres(
           config => config.GetSection("Postgres").Get<PostgresConnectionOptions>()!,
           config => new PostgresResilienceOptions(config.GetValue<int>("Resilience:RetryCount"))),
       configuration,
       environment);
   ```

   Parameterless modules use `services.UseModule<TModule>(configuration, environment)`.

   The composition root passes the read as a lambda: `new ModuleCarrierClient(c => c.GetRequired<CarrierClientSettings>("CarrierClient"))`, or from the validated `AppSettings` (`c => c.Get<AppSettings>()!.CarrierClient`). The section name lives in the one place that knows the configuration, and a missing section fails at startup.
2. **Modules wrap extensions.** Where a project ships an `Add*` extension (e.g. `AddSnsMessageBroker`), the module calls it, so the same registrations are also available without a module.

Modules live under `DependencyInjection/Module/` and are named `Module<Concern>` (`ModulePostgres`, `ModuleCarrierClient`). `Core.*` projects ship plain [`IServiceCollection`](https://learn.microsoft.com/dotnet/api/microsoft.extensions.dependencyinjection.iservicecollection) extensions instead (e.g. `AddLocalEventBus()`), since they have no configuration to receive.

## Overriding a toolkit registration

Toolkit modules and `Add*` extensions register their services with `TryAdd` (`TryAddKeyed*` for keyed services, `TryAddEnumerable` for services meant to add up), so the first registration of a service type wins. To use your own implementation:

- **Register it before the toolkit module**, for example in a company module applied first, or
- **`services.Replace(...)` after it**, when you cannot control the order.

```csharp
services.AddSingleton<IHealthResponseWriter, AcmeHealthResponseWriter>(); // before: the toolkit default is skipped
services.UseModule(new ModuleLibConfiguration<ModuleAppSettings, AppSettings>(), configuration, environment);
services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider())); // after: replaces explicitly
```

The startup bases help with the order. `WebAppStartupBase` and `JobStartupBase` apply the settings module first, then call your `ConfigureWebCustomServices` / `ConfigureJobCustomServices` hook, and only then add the runtime defaults (`CorrelationIdOptions`, `IHttpContextAccessor`, `ICachedSecretManagementService`, `TimeProvider.System`) with `TryAdd`, so whatever the hook registers wins. The settings module is applied once, even when `ModuleLibConfiguration` applies it again from the hook, so list-valued settings are not bound twice.

The exceptions to "first registration wins":

| Registration | Behavior | Why |
|---|---|---|
| Options objects you pass to a module or extension (SQS and SNS options, database connection and resilience options, UI options) | `Replace` | An explicit argument must not be ignored. |
| `CorrelationIdOptions` | `Replace` only when you pass options or a factory that returns them (`AddCorrelationId(options)`, `ModuleCorrelationId` or `ModuleTelemetry` with a factory); `TryAdd` otherwise (`AddCorrelationId()`, the modules without a factory); `AddCorrelationId(Action<IServiceCollection>)` runs only your delegate | A module that passes nothing must not overwrite the names a company module set earlier. |
| `IHealthCheck` (`AddHealthCheck<T>()`, the database health reports), `IOutboundMessageEnricher`, `ILoggerProvider`, `IStartupFilter`, `IHostedService` | `TryAddEnumerable` | Several are expected; they add up without duplicating an implementation. |
| `AddStatsDTelemetry` / `ModuleStatsDTelemetry` | plain `Add` of `IMetricRecorder` | The one deliberate replacement: call it once, in your telemetry module, and register a decorator right after it (see [Observability](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html#decorating-the-recorder)). |
| `ToolkitRestPipelineStep` (`AddToolkitRestPipelineStep`) | plain `Add` | Every step is a distinct delegate of the same type; `TryAddEnumerable` would collapse them. Steps run in registration order. |
| Keyed publishers (`topic`, `queue`, `kafka`, see `MessageBrokerPublisherKeys`) and the database `writer`/`reader` pools, policies and per-provider units of work | `TryAddKeyed*` | Override one key without touching the others. |

AWS clients are services like any other: `IAmazonSQS` and `IAmazonSimpleNotificationService` (scoped), `IAmazonKeyManagementService` and `IAmazonSecretsManager` (singletons) are added with `TryAdd`, so pre-register one to set its region, credentials or service URL. Options still come from module arguments (`Func<IConfiguration, TOptions>`), not from `IOptions<T>`, except where a package README says otherwise (for example `HealthEndpointOptions`, `ToolkitSwaggerOptions`, `ExceptionHandlingOptions` and `RequestLoggingOptions`, which are configured with `services.Configure<T>(...)`).

## Opting out or adapting

| You want to... | Do this |
|---|---|
| Keep your `IServiceCollection` extensions | Keep them. Every toolkit module wraps an `Add*` extension or plain registrations you can call directly, so modules are never the only entry point. |
| Adopt modules step by step | Write one module per adapter (rule 2) and apply it with `services.UseModule(...)` from your `Startup`; see the [recipe](https://anarchy-io.github.io/anarchy-toolkit/guides/onboarding-recipes.html#write-a-module). |
| Keep [`IOptions<T>`](https://learn.microsoft.com/dotnet/api/microsoft.extensions.options.ioptions-1) | Keep it. `ModuleAppSettingsBase` is optional; you can pass `c => c.GetSection("X").Get<T>()!` to toolkit modules from any settings model. |
| Use another container ([Autofac](https://autofac.org/), ...) | Modules only touch `IServiceCollection`, which other containers populate from. |

**What you lose by opting out:** start-up validation of all settings in one place, and the one-line wiring of `ModuleLibConfiguration` (settings and telemetry together, plus secrets when you opt in with `WithSecretManagement(...)`, e.g. `new ModuleAwsSecretManagement()` from `Bootstrap.Aws`).
