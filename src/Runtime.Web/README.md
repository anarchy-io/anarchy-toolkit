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
exception page (local environments only), routing, authentication, authorization, `LoggingMiddleware`,
`ExceptionMiddleware`, and the controllers. The order is fixed; there is no hook between the steps yet.

- **`LoggingMiddleware`** logs `Finished {Method} request for route {Path} with code {StatusCode}` at Information
  for every request that reaches it, and records `logging_middleware.invoke_async.execution_time` (seconds) tagged
  `success` (2xx), `status_code`, `controller`, `controller_action` and `request_method`. It is always on.
- **`ExceptionMiddleware`** catches unhandled exceptions, logs them and answers `400` for `InvalidOperationException`
  and `JsonException`, otherwise `500` (a `UnitOfWorkSessionException` is unwrapped to its root cause first). The body
  is an `ExceptionReport` (`FinalException`, `OriginalException`, `Stack` with every inner exception's type and
  message) in every environment, deployed ones included. Mark an action with `[IgnoreExceptionHandling]` to let its
  exceptions through untouched. See the [exceptions convention](https://anarchy-io.github.io/anarchy-toolkit/conventions/exceptions.html).

## Authentication

`AddToolkitAuthentication(appSettings, environment)` uses JWT bearer tokens with `IAuthServiceAppSettings.AuthService.Host`
as the authority. In remote environments tokens are validated against it, without audience validation. In local
environments (see `IsLocal()` in `Anarchy.Toolkit.Bootstrap`) tokens are read without validating their signature, so
an unknown environment name, which counts as remote, never accepts unsigned tokens.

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
