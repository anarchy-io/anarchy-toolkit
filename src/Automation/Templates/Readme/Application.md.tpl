# {{ProjectName}}

{{Purpose}}
## Where it fits

This is the only project of the `{{Layer}}` layer, the final one of this single-application solution
(`{{Layers}}`). It is the composition root: it references `{{Lower}}` and nothing references it. Code the application
needs from a lower layer belongs in that layer's library (settings in `Infrastructure`, modules in `Bootstrap`, ...);
keep here what only makes sense for this host: the entry point, the startup under `Composition/`{{Extra}}.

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

## Run it

```bash
make run_app
```

## Learn more

- [Layering](https://anarchy-io.github.io/anarchy-toolkit/conventions/layering.html) and [code organization](https://anarchy-io.github.io/anarchy-toolkit/conventions/code-organization.html#single-application).
- [Dependency injection](https://anarchy-io.github.io/anarchy-toolkit/conventions/dependency-injection.html): composing the application from modules.
{{Links}}
