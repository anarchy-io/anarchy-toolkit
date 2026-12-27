# Anarchy.Toolkit.Runtime.Web

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Shared ASP.NET Core REST API pipeline and presentation helpers.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Web
```

- Build an API using `RestApiWebAppStartupBase` and the web entry-point bases for native or container hosting; AWS Lambda hosting lives in `Anarchy.Toolkit.Runtime.Web.Aws`.
- Compose the supplied middleware, JWT bearer authentication with scope policies (`RequireScope`, no IdentityServer dependency), JSON converters and validation attributes around your application's endpoints.
- `UseToolkitHealthEndpoints()` serves the health endpoints on every host (plain web, container and Lambda): see [Health endpoints](#health-endpoints). Application-specific scopes and endpoints remain in the consumer.
- Host-builder hooks run before the toolkit first evaluates the environment, so presets can call `AppEnvironments.Configure`/`Attach` and add configuration sources there: `RunWebHost<Startup>(args, new WebHostOptions(), configureWebHostBuilder)` and `RunContainerWebHost<Startup>(args, configureWebApplicationBuilder, configureAppConfiguration, options)`. `WebHostOptions` sets the local ports (5000/5001 by default); `ContainerWebHostOptions` sets the container port (default `PORT`, else 3000) and the proxies or networks trusted for forwarded headers (default: any proxy). The hosts register `IAppHostContext` with `HostKind.Web` and `HostKind.Container`.
- Swagger is opt-in: add `Anarchy.Toolkit.Runtime.Web.Swagger` and call `AddToolkitSwagger(ApiName, AppSettings, Environment)` from the startup. Without it, this package references neither Swashbuckle nor Microsoft.OpenApi.

## When to use it

Use this package to host a toolkit-based REST API on ASP.NET Core (natively or in a container; AWS Lambda through `Runtime.Web.Aws`) while sharing startup, authentication, health and error-handling conventions. It supplies infrastructure around your endpoints; it does not define your application's API contracts or business logic.

## How to use it

1. Define application settings and a settings module, then derive a startup from `RestApiWebAppStartupBase<TAppSettingsDiModule, TAppSettings>`. Register your services and configure authorization scopes in its service-configuration hook.
2. Implement controllers with explicit request/response types and call application services rather than database repositories directly. Keep transport DTOs separate from domain entities.
3. Register your health checks with `AddHealthCheck<T>()` (scoped `IHealthCheck` services) or a provider's reports (`AddPostgresHealthReports()`); nothing is needed when there are none.
4. Use `WebAppEntryPoint.RunWebHost<Startup>(args)` for a native host and an `AwsWebAppEntryPointBase` implementation (from `Anarchy.Toolkit.Runtime.Web.Aws`) for Lambda. Configure real authentication, secrets and environment-specific settings before deployment.

The [sample API startup](https://github.com/anarchy-io/anarchy-toolkit/blob/main/samples/Samples.Api/Composition/SampleApiStartup.cs), [native entry point](https://github.com/anarchy-io/anarchy-toolkit/blob/main/samples/Samples.Api/EntryPointLocal.cs) and [Lambda entry point](https://github.com/anarchy-io/anarchy-toolkit/blob/main/samples/Samples.Api/EntryPointLambda.cs) show the complete structure. Test the HTTP pipeline with `Testing.Runtime.Web` (and the Lambda pipeline with `Testing.Runtime.Web.Aws`).

See the [endpoint guide](https://anarchy-io.github.io/anarchy-toolkit/conventions/endpoints.html), [API sample](https://github.com/anarchy-io/anarchy-toolkit/tree/main/samples/Samples.Api) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Request pipeline

`UseToolkitHostRestApi` installs, in this order: the toolkit's static files (the web root plus the embedded assets),
the [health endpoints](#health-endpoints), `UseCorrelationId()`, HTTPS redirection, response compression, the developer
exception page (local environments only), routing, **the after-routing hook**, authentication, authorization,
`LoggingMiddleware`, `ExceptionMiddleware`, **the module pipeline steps**, **the before-endpoints hook**, and the
controllers.

- **Module pipeline steps.** A module adds REST middleware with `services.AddToolkitRestPipelineStep(app => ...)`.
  Steps add up (plain `Add`), run in registration order right before the before-endpoints hook, and see the
  authenticated user like it does. The UI pipeline does not apply them.

- **Hooks.** Override `OnAfterRouting(app)` in your `RestApiWebAppStartupBase` for middleware that needs the route but
  must run before authentication (CORS, rate limiting), and `OnBeforeEndpoints(app)` for middleware that needs the
  authenticated user: it is logged and its exceptions are mapped like a controller's. Without the startup base, pass
  them to `UseToolkitHostRestApi(environment, onAfterRouting, onBeforeEndpoints)`. Override
  `ConfigureFrameworkServices(services, mvcBuilder)` to add formatters, filters or other MVC services after the
  toolkit's controllers and JSON options.
- **`LoggingMiddleware`** logs `Finished {Method} request for route {Route} with code {StatusCode}` at Information
  for every request that reaches it and does not throw. `{Route}` is the matched route pattern (`orders/{id}`), or
  `unmatched`; the requested path is never logged by it, since it may carry identifiers or secrets. Turn the middleware
  off with `services.Configure<RequestLoggingOptions>(o => o.Enabled = false)`. It records:
  - `logging_middleware.invoke_async.execution_time` (seconds), tagged `success` (2xx), `status_code`, `controller`,
    `controller_action`, `request_method` (a standard method, or `OTHER`) and `cold_start` (`true` for the first
    request to each controller action, then `false`; absent when no action matched). A request that throws is
    recorded too, with `success=false` and status `500`, or the status already sent if the response had started.
  - `logging_middleware.invoke_async.jit_time` (seconds), for cold requests only, tagged `controller` and
    `controller_action`: the JIT compilation time spent while the request ran. The runtime measures it for the whole
    process, so it includes the compilation caused by concurrent requests.

  At most 1024 actions are tracked; any further ones are reported with `cold_start=false`.
- **`ExceptionMiddleware`** catches unhandled exceptions, logs them and writes the response the registered
  `IExceptionResponseMapper` returns. The default, `DefaultExceptionResponseMapper`, answers `400` for
  `InvalidOperationException` and `JsonException`, otherwise `500` (a `UnitOfWorkSessionException` is unwrapped to its
  root cause first). Mark an action with `[IgnoreExceptionHandling]` to let its exceptions through untouched. See the
  [exceptions convention](https://anarchy-io.github.io/anarchy-toolkit/conventions/exceptions.html).

### Error bodies

Configure them with `services.Configure<ExceptionHandlingOptions>(...)` (or `AddToolkitExceptionHandling(...)`):

| Option | Default | Effect |
|---|---|---|
| `IncludeExceptionDetails` | `null`: only in local environments (`IsLocal()`) | With details the body is an `ExceptionReport` (`FinalException`, `OriginalException`, `Stack` with every inner exception's type and message). Without them it is `{ "finalException": GenericMessage, "exceptionType": "<final type>" }`: no inner messages, no sources. |
| `UseProblemDetails` | `false` | Answer with an RFC 9457 `application/problem+json` body (`status`, `title`, `detail`, `instance`, `exceptionType`, plus `originalException` and `stack` with details), following the same redaction rule. |
| `GenericMessage` | `An error occurred while processing the request.` | The message written when details are hidden. |

To change status codes or bodies, register your own `IExceptionResponseMapper` (the default is added with `TryAdd`)
or derive from `DefaultExceptionResponseMapper` and override `GetStatusCode`.

### Building blocks

`UseToolkitHostRestApi` is a convenience: each step is public, so a startup can compose its own pipeline.

| Block | Does |
|---|---|
| `UseToolkitRestApiStaticFiles(environment)` | The web root, then the embedded assets |
| `UseToolkitHealthEndpoints()` | The health endpoints |
| `UseToolkitMiddlewaresRest(environment, onAfterRouting, onBeforeEndpoints)` | `UseToolkitCommonMiddlewares`, `UseToolkitLogging`, `UseToolkitExceptionHandling`, `UseToolkitRestPipelineSteps`, then the before-endpoints hook |
| `UseToolkitRestPipelineSteps()` | The steps registered with `AddToolkitRestPipelineStep`, in registration order |
| `UseToolkitCommonMiddlewares(environment, onAfterRouting)` | Correlation id, HTTPS redirection, compression, `UseToolkitLocalDevExceptionPage`, routing, the hook, authentication, authorization |
| `UseToolkitLogging()` / `UseToolkitExceptionHandling()` | `LoggingMiddleware` (unless disabled) / `ExceptionMiddleware` |
| `UseToolkitEndpointsRest()` | Maps the controllers |

`WebAppEntryPoint` exposes its hosts' blocks too: `CreateWebHostBuilder<TStartup>` and `ConfigureToolkitKestrel` (local),
`CreateContainerBuilder`, `ConfigureToolkitForwardedHeaders`, `app.UseToolkitForwardedHeaders()` and
`ResolveContainerPort()` (container). See [Composing Your Own Startup](https://anarchy-io.github.io/anarchy-toolkit/guides/composing-startup.html).

`WebAppStartupBase.ConfigureServices` runs `DiFactory.AddSettings`, `ConfigureWebCustomServices`, `DiFactory.AddDefaults`,
`AddToolkitExceptionHandling`, `AddToolkitRequestLogging`, `AddCompressionProviders`, `AddToolkitControllers`,
`AddToolkitNewtonsoft`, `AddToolkitJsonOptions` and `ConfigureFrameworkServices`, each of them public.

## Authentication

`AddToolkitAuthentication(appSettings, environment, configure)` uses JWT bearer tokens with
`IAuthServiceAppSettings.AuthService.Host` as the authority. With the default `ToolkitJwtOptions`, tokens are validated
against it in remote environments, without audience validation, and read without validating their signature in local
environments (see `IsLocal()` in `Anarchy.Toolkit.Bootstrap`), so an unknown environment name, which counts as remote,
never accepts unsigned tokens.

| `ToolkitJwtOptions` | Default | Effect |
|---|---|---|
| `Authority` | `AuthService.Host` | Metadata, signing keys and issuer; HTTPS metadata is required for `https` authorities only |
| `ValidAudiences` | empty: not validated | Accepted audiences, enforced by both handlers |
| `ValidIssuers` | empty | Issuers accepted on top of the authority's |
| `SchemeName` | `Bearer` | The authentication scheme |
| `AllowUnsignedTokens` | `null`: local environments only | `true` anywhere else must be explicit; `false` rejects unsigned tokens locally too |
| `ConfigureEvents` | none | Adds bearer event handlers that run after the toolkit's logging handlers |

The two handlers are public blocks too: `AddToolkitJwtAuthentication(configure)` (signed tokens) and
`AddToolkitLocalAuthentication(configure)` (`UnsignedJwtAuthenticationHandler`, the explicit opt-in to unsigned tokens).
`JwtBearerEventsBuilder.Build(configure)` composes custom handlers with the toolkit's.

## Health endpoints

`UseToolkitHealthEndpoints()` is part of `UseToolkitHostRestApi` (so the plain web host and the Lambda entry point serve it) and the container host adds it in front of any startup pipeline; adding it twice has no effect. It answers `GET` (and `HEAD`) only, other methods get `405`.

| Path (`HealthEndpointOptions`) | Default body | Default status |
|---|---|---|
| `InstancePath` = `/health/instance` | `{"status":"healthy"}` | `200` |
| `ServicesPath` = `/health/services` | the report: `Passed`, `Duration`, `Tests` (`Name`, `Result`, `TestedAt`, `Duration`, `Problem`) | `200`, or `500` when a check fails |
| `StatusPath` = `/health/status` | build metadata, up-time and versions, snake_case (`ApplicationStatusOutput`) | `200` |

- **Anonymous by design.** The middleware runs after static files and before HTTPS redirection, routing, authentication, authorization and `LoggingMiddleware`, so load balancers probe it over plain HTTP without credentials and probes are not logged per request (the services check still records its duration through `AppTelemetry`).
- **Scoped checks.** Every request resolves the `IHealthCheck` services from its own scope, so a check may depend on scoped services such as a database connection.
- **Details.** `ExposeDetails` (default: on locally, off in deployed environments) only decides whether the default writer shows exception text in `Problem`; outcomes stay visible.
- **Custom contract.** Register your own `IHealthResponseWriter` (the default is added with `TryAdd`) to change bodies and status codes, for example `200` with a failed report, and `services.Configure<HealthEndpointOptions>(...)` to change the paths. A writer always receives the full report.
- **`HealthController`** stays public but is no longer discovered as a controller (`[NonController]`): the middleware serves the path first, and the controller would otherwise keep answering `/health/services` after `ServicesPath` changes. As a consequence the health endpoints no longer appear in Swagger.
- **`/health/status` on web hosts** reads the registered `IBuildMetadata` (or `ApplicationInformation`), else the entry assembly's name, version and target framework.

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Newtonsoft.Json](https://www.nuget.org/packages/Newtonsoft.Json) (through `Microsoft.AspNetCore.Mvc.NewtonsoftJson`) | Controllers serialize JSON with Newtonsoft; the exception middleware maps its errors | No: configured by the startup |
| [Microsoft.IdentityModel.JsonWebTokens](https://www.nuget.org/packages/Microsoft.IdentityModel.JsonWebTokens) and [System.IdentityModel.Tokens.Jwt](https://www.nuget.org/packages/System.IdentityModel.Tokens.Jwt) | Validate JWT bearer tokens and read their scopes | No |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
