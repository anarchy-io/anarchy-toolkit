## Toolkit composition

The generated `Startup` uses the Toolkit host base classes for the web/job pipeline, health features, and application
settings. Its `ModuleLibBootstrap` composition registers the validated `AppSettings` as `IAppSettings` and registers
`ICoreTelemetry`/`AppTelemetry` through the Toolkit defaults. These registrations are singletons; keep them if you add
Toolkit services that depend on settings or telemetry. If you replace the generated module, register the required
settings through `ModuleAppSettingsBase<TAppSettings>` (or register `IAppSettings` as a singleton yourself) and call
`services.AddCoreTelemetry()` for `ICoreTelemetry` and `AppTelemetry`.

Serilog is optional. To add it, reference `Anarchy.Toolkit.Infrastructure.Telemetry.Serilog` and a Serilog sink package,
import its DI extension namespace, then register it in the Startup service hook:

```csharp
services.AddSerilogTelemetry(logger => logger.WriteTo.Console());
```

This adds Serilog as a logging provider on top of the Toolkit's provider-neutral telemetry; the default scaffold does not
add Serilog or change its logging behavior.

