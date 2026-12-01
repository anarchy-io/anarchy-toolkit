# Anarchy.Toolkit.Runtime.Web.Aws

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

AWS Lambda hosting for toolkit REST APIs behind API Gateway.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Web.Aws
```

- Derive the Lambda handler from `AwsWebAppEntryPointBase<TStartup>`; it adds the `X-Amzn-Trace-Id` middleware and registers `IAmazonRequestContext`.
- Override `ConfigureWebHostBuilder(IWebHostBuilder)` to customise the host before the toolkit first evaluates the environment (it is called first in `Init`, before `ConfigureAppConfiguration`): call `AppEnvironments.Configure`/`Attach` or add configuration sources there. The Lambda runtime builds the host from the base constructor, so the hook must not use derived-class state. The entry point registers `IAppHostContext` with `HostKind.Lambda`.
- Other hosts behind AWS opt into the trace id middleware with `app.UseAmazonTraceId()`.
- `AspNetCoreServerHelper.StripLeadingPathPrefix` removes an API Gateway stage prefix from request paths.

## When to use it

Use this package for APIs deployed as AWS Lambda functions. Native and container hosts only need `Anarchy.Toolkit.Runtime.Web`.

## How to use it

```csharp
public sealed class EntryPointLambda : AwsWebAppEntryPointBase<Startup>;
```

- **Triggers.** The entry point is an `APIGatewayProxyFunction`: it serves API Gateway REST APIs, and HTTP APIs only with payload format 1.0. HTTP API payload 2.0 and Application Load Balancer events are not supported by this base class.
- **Health.** The startup pipeline serves `/health/instance`, `/health/services` and `/health/status` on Lambda too (see `UseToolkitHealthEndpoints()` in `Anarchy.Toolkit.Runtime.Web`); route them to the function like any other path.
- **Telemetry flush.** The entry point does not flush metrics at the end of an invocation. With a buffering recorder (for example DogStatsD), flush `AppTelemetry.Metrics` yourself when it implements `IFlushableMetricRecorder`, as described in `Anarchy.Toolkit.Infrastructure.Telemetry.StatsD`.
- **Single-page apps.** The toolkit does not serve a single-page app from Lambda. Put a CDN with object storage in front and route the API and health paths to the function; a local fallback is your own `MapFallbackToFile` after the endpoints.

See the [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
