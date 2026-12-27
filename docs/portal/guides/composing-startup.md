# Composing Your Own Startup

The toolkit's startup bases and grouped extensions (`WebAppStartupBase`, `UseToolkitHostRestApi`, `DiFactory`,
`AddToolkitAuthentication`, `WebAppEntryPoint`, `AppHostBuilder`, `AddToolkitSwagger`, the AWS entry points, the
worker health registrations) are **conveniences**. Each is a fixed sequence of public building blocks. Keep using the
bundle when its order suits you; when it does not, call the blocks yourself, in the order below, and leave out or
replace the ones you need to.

> **A guide, not a rule.** Grouped extensions stay the default and keep calling their blocks in the order documented
> here, so composing your own is never required.
{: .notice--info}

## Bundles and their blocks

### `DiFactory<TAppSettingsDiModule, TAppSettings>` (Runtime)

| Block | Does |
|---|---|
| `DiFactory.AddSettings(services, configuration, environment)` | The environment, the memory cache and the settings module, once (`UseAppSettingsModuleOnce`) |
| *your registrations* | Registered here, they win over the defaults below |
| `DiFactory.AddDefaults(services)` | With `TryAdd`: `CorrelationIdOptions`, `IHttpContextAccessor`, `ICachedSecretManagementService`, `TimeProvider.System`; once: `MetricsFlushOnShutdownService` |

`ModuleLibConfiguration` applies the settings module, `ModuleTelemetry` and the secret management module; its two own
registrations are blocks too: `AddLocalSecretManagementFallback(environment)` (the in-memory secret service in local
environments) and `AddApplicationContext()` (from `ModuleTelemetry`).

### `WebAppStartupBase.ConfigureServices` (Runtime.Web)

1. `DiFactory.AddSettings`
2. `ConfigureWebCustomServices(services)` (your hook)
3. `DiFactory.AddDefaults`
4. `AddToolkitExceptionHandling()`: the `IExceptionResponseMapper` and `ExceptionHandlingOptions`
5. `AddToolkitRequestLogging()`: the state behind the request logging's `cold_start` tag
6. `AddCompressionProviders()`
7. `AddToolkitControllers()`, `.AddToolkitNewtonsoft()`, `.AddToolkitJsonOptions()`
8. `ConfigureFrameworkServices(services, mvcBuilder)` (your hook)

`RestApiWebAppStartupBase` adds `AddToolkitAuthentication(AppSettings, Environment)` in step 2 when the settings
implement `IAuthServiceAppSettings`.

### `UseToolkitHostRestApi` (Runtime.Web)

1. `UseToolkitRestApiStaticFiles(environment)`
2. `UseToolkitHealthEndpoints()`
3. `UseToolkitMiddlewaresRest(environment, onAfterRouting, onBeforeEndpoints)`, which is
   `UseToolkitCommonMiddlewares(environment, onAfterRouting)` (correlation id, HTTPS redirection, compression,
   `UseToolkitLocalDevExceptionPage`, routing, **after-routing hook**, authentication, authorization),
   `UseToolkitLogging()`, `UseToolkitExceptionHandling()`, `UseToolkitRestPipelineSteps()`, then the
   **before-endpoints hook**
4. `UseToolkitEndpointsRest()`

`RestApiWebAppStartupBase` passes its `OnAfterRouting` and `OnBeforeEndpoints` overrides as the hooks.
`UseToolkitRestPipelineSteps()` applies the steps modules registered with
`services.AddToolkitRestPipelineStep(app => ...)`, in registration order, so they see the authenticated user, are logged
and have their exceptions mapped, while the startup's `OnBeforeEndpoints` still runs last. REST only: the UI pipeline
does not apply them.

### `AddToolkitAuthentication` (Runtime.Web)

Builds `ToolkitJwtOptions` (`Authority = AuthService.Host`, then your `configure`), then calls
`AddToolkitLocalAuthentication(...)` when unsigned tokens are allowed (by default: local environments only) and
`AddToolkitJwtAuthentication(...)` otherwise. Call either block directly to choose yourself.

### `WebAppEntryPoint` (Runtime.Web)

| Host | Blocks |
|---|---|
| Local (`RunWebHost`) | `CreateWebHostBuilder<TStartup>(args, options, configureWebHostBuilder)`: the default builder, your hook, `HostKind.Web`, `UseStartup<TStartup>()`, `ConfigureToolkitKestrel(builder, options)`; then `Build()` and `Run()` |
| Container (`RunContainerWebHost`) | `CreateContainerBuilder(args, configureWebApplicationBuilder, configureAppConfiguration, options)`: the builder, your hook, your configuration sources, environment variables, the port (`options.Port`, else `ResolveContainerPort()`), `ConfigureToolkitForwardedHeaders(services, options)`, `HostKind.Container`; then the startup's `ConfigureServices`, `Build()`, `app.UseToolkitForwardedHeaders()`, `app.UseToolkitHealthEndpoints()` and the startup's `Configure` |

### `AppHostBuilder` (Runtime)

`ForJob` and `ForWorker` build `CreateJobBuilder<TStartup>(...)` and `CreateWorkerBuilder<TStartup>(...)`, both on
`CreateBaseBuilder<TStartup>(appRunnerType, kind, configureHostBuilder, configureAppConfiguration)`: the default builder,
your hook, your configuration sources and environment variables, the `IAppHostContext`, and
`UseStartup<TStartup>(appRunnerType)` (also `UseStartup(Type, appRunnerType)` for a type known at run time). The worker
builder adds systemd (unless `UseSystemd = false`) and the `ASPNETCORE_` variables. Take the builder, add to it, then
`Build()`.

### Swagger (Runtime.Web.Swagger)

`AddToolkitSwagger(...)` is `AddToolkitSwaggerGen(...)` plus a startup filter that puts `UseToolkitSwagger(...)` in front
of the pipeline. Pass `addToPipeline: false` and call `app.UseToolkitSwagger(...)` where you want it, or its blocks:
`UseToolkitSwaggerStaticFiles(environment)`, `UseToolkitSwaggerRootRedirect()`, `UseSwagger()` and
`UseToolkitSwaggerUI(environment, apiName, titlePrefix)`. `UseToolkitSwagger` never adds Swagger twice.

### AWS Lambda entry points (Runtime.Web.Aws)

Both entry points run the same host steps: `ConfigureWebHostBuilder(builder)` (your hook), `ConfigureAppConfiguration`
(your sources) and environment variables, `HostKind.Lambda`, the X-Ray trace id middleware (the block is
`app.UseAmazonTraceId()`), `ModuleAwsRequestContext` and the startup. They flush buffered metrics after every
invocation. See the [Lambda building blocks](../packages/Runtime.Web.Aws/README.md#building-blocks) for the ordered
sequence.

### Worker health (Runtime.Workers)

`AddServiceHealthCheckWorker(assembly)` and `AddInProcessApplicationHealth(assembly)` call
`AddApplicationHealthEndpoints(assembly)`, which registers the build metadata, then `AddApplicationHealthCore()` (the
health endpoint defaults, `ApplicationInformation` and `ApplicationHealthApi`). Serve them with
`UseInProcessApplicationHealth` on the host builder or `app.UseApplicationHealthEndpoints()` in a web pipeline.

## Host-builder hooks per host kind

| Host | Hook | Runs |
|---|---|---|
| Job, worker (`JobEntryPointBase`, `WorkerEntryPointBase`, `LambdaJobEntryPointBase`) | override `ConfigureHostBuilder(IHostBuilder)` | On the fresh builder, before the toolkit's callbacks |
| Lambda web (`AwsWebAppEntryPointBase`, `AwsWebAppMultiTriggerEntryPointBase`) | override `ConfigureWebHostBuilder(IWebHostBuilder)` | First in the web host's initialization |
| Local web | the `configureWebHostBuilder` delegate of `RunWebHost` / `CreateWebHostBuilder` | Before the toolkit's callbacks |
| Container web | the `configureWebApplicationBuilder` delegate of `RunContainerWebHost` / `CreateContainerBuilder` | Right after the builder is created |

Set the environment options there (`AppEnvironments.Configure` or `AppEnvironments.Attach`): the hooks run before the
toolkit first evaluates the environment, so `IsLocal()` already follows them in `ConfigureAppConfiguration` and in the
startup. The hooks run from the entry point's constructor, so they must not use derived-class state.

## Host-specific registrations

Every host registers an `IAppHostContext` (`HostKind`: `Web`, `Container`, `Lambda`, `LambdaJob`, `Job`, `Worker`) with
`TryAdd` before the startup's `ConfigureServices`. A startup or module shared by several hosts reads it with
`services.FindAppHostContext()` and registers what only one host needs:

```csharp
if (services.FindAppHostContext()?.Kind is HostKind.Lambda or HostKind.LambdaJob)
    services.AddSingleton<IClock, LambdaClock>();
```
