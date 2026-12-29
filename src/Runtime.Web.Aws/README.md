# Anarchy.Toolkit.Runtime.Web.Aws

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

AWS Lambda hosting for toolkit REST APIs behind API Gateway.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Web.Aws
```

- Derive the Lambda handler from `AwsWebAppMultiTriggerEntryPointBase<TStartup>` (every trigger, response streaming) or `AwsWebAppEntryPointBase<TStartup>` (REST APIs only); both add the `X-Amzn-Trace-Id` middleware, register `IAmazonRequestContext` and flush buffered metrics after every invocation.
- Override `ConfigureWebHostBuilder(IWebHostBuilder)` to customise the host before the toolkit first evaluates the environment (it is called first, before `ConfigureAppConfiguration`): call `AppEnvironments.Configure`/`Attach` or add configuration sources there. It must not use derived-class state. The entry points register `IAppHostContext` with `HostKind.Lambda`.
- Other hosts behind AWS opt into the trace id middleware with `app.UseAmazonTraceId()`.
- `AspNetCoreServerHelper.StripLeadingStagePrefix` removes an API Gateway stage prefix at a path-segment boundary.
  `StripLeadingPathPrefix` still uses textual matching for callers that want it.

## When to use it

Use this package for APIs deployed as AWS Lambda functions. Native and container hosts only need `Anarchy.Toolkit.Runtime.Web`.

## How to use it

```csharp
public sealed class EntryPointLambda : AwsWebAppMultiTriggerEntryPointBase<Startup>;
```

Point each function's handler at the method of its trigger:

| Trigger | Handler |
|---|---|
| API Gateway HTTP API, payload 2.0 (**recommended for new APIs**) | `MyApi::MyApi.EntryPointLambda::HttpApiV2HandlerAsync` |
| API Gateway REST API, or HTTP API payload 1.0 | `MyApi::MyApi.EntryPointLambda::RestApiHandlerAsync` |
| Application Load Balancer | `MyApi::MyApi.EntryPointLambda::AlbHandlerAsync` |

Each trigger gets its own `Amazon.Lambda.AspNetCoreServer` function, created on its first invocation, so a function
deployed for one trigger builds a single host. `ConfigureHostBuilder(IHostBuilder)` and `OnHostCreated(IHost)` are the
other hooks.

`AwsWebAppEntryPointBase<TStartup>` keeps working as before for existing functions: it is an `APIGatewayProxyFunction`
(handler `...::FunctionHandlerAsync`) and serves REST APIs and HTTP APIs with payload 1.0 only.

- **Health.** The startup pipeline serves `/health/instance`, `/health/services` and `/health/status` on Lambda too, through every trigger (see `UseToolkitHealthEndpoints()` in `Anarchy.Toolkit.Runtime.Web`); route them to the function like any other path.
- **Telemetry flush.** After every invocation the entry points flush the active recorder when it implements `IFlushableMetricRecorder` (for example DogStatsD), so buffered metrics leave before the execution environment is frozen. A failed flush is logged as a warning, never thrown.
- **Single-page apps.** The toolkit does not serve a single-page app from Lambda. Put a CDN with object storage in front and route the API and health paths to the function; a local fallback is your own `MapFallbackToFile` after the endpoints.

## Building blocks

Both Lambda entry-point bases use the same host initialization sequence. Its steps and the per-invocation flush are:

| Block | Does |
|---|---|
| `ConfigureWebHostBuilder(builder)` | Runs your hook before the toolkit evaluates the environment |
| `ConfigureAppConfiguration` | Adds your configuration sources, then environment variables |
| `TryAddAppHostContext(HostKind.Lambda)` | Registers the host kind unless already supplied |
| `UseAmazonTraceId()` | A startup filter puts the X-Ray trace id middleware in front of the pipeline |
| `ModuleAwsRequestContext` | Registers the AWS request context |
| `UseStartup<TStartup>()` | Uses the application's startup |
| `FlushMetricsAsync()` | After each invocation, flushes a flushable recorder; failures are logged, not thrown |

The filter is registered during host initialization; the middleware runs when the pipeline is built. See
[Composing Your Own Startup](https://anarchy-io.github.io/anarchy-toolkit/guides/composing-startup.html).

## Response streaming

Override `ResponseStreaming` to return `true` and the response is written to the Lambda response stream as the
application flushes it (for example NDJSON, one item per `FlushAsync`), instead of being buffered; the handler returns
`null`. The setting applies to the whole function. Deploy `EntryPointLambda` for buffered responses and
`EntryPointLambdaStreaming` for streamed responses as two separate functions from the same API assembly. For a
streaming function URL, use `MyApi::MyApi.EntryPointLambdaStreaming::HttpApiV2HandlerAsync` as the second handler string.

Generate both entry points with `anarchy-toolkit scaffold api MyApi --lambda-api --response-streaming`. In an existing
application using `AwsWebAppMultiTriggerEntryPointBase<TStartup>`, remove `sealed` from `EntryPointLambda` and add
the subclass below. It inherits the buffered entry point's host-builder hooks and configuration sources.

```csharp
public sealed class EntryPointLambdaStreaming : EntryPointLambda
{
    protected override bool ResponseStreaming => true;
}
```

The function must be invoked in streaming mode, for example through a function URL (AWS CDK):

```typescript
const streaming = new lambda.Function(this, 'OrdersExport', {
  runtime: lambda.Runtime.DOTNET_10,
  handler: 'MyApi::MyApi.EntryPointLambdaStreaming::HttpApiV2HandlerAsync',
  code: lambda.Code.fromAsset('publish'),
});
streaming.addFunctionUrl({
  authType: lambda.FunctionUrlAuthType.AWS_IAM,
  invokeMode: lambda.InvokeMode.RESPONSE_STREAM,
});
```

## Lambda SnapStart

With [SnapStart](https://docs.aws.amazon.com/lambda/latest/dg/snapstart.html) Lambda initializes the function once,
freezes it, and restores copies of it. Register an `IProcessSnapshotParticipant` (`Anarchy.Toolkit.Core`) to act on both
events; the entry point registers the hooks, and without SnapStart they never run:

```csharp
public sealed class CatalogWarmUp(ICatalog catalog) : IProcessSnapshotParticipant
{
    public Task BeforeSnapshotAsync() => catalog.LoadAsync();
}

services.AddProcessSnapshotParticipant<CatalogWarmUp>();
```

- Before the snapshot, participants run in ascending `Order` (default `0`); after a restore, in descending order. The
  database pools of the provider modules use the highest order, so they are cleared after your warm-up and before
  anything else on restore.
- A failing participant is logged and the others still run. Participants are singletons.
- Warm-up belongs to the application: authenticate, exercise serializers, or send requests from a participant.
- `AwsWebAppMultiTriggerEntryPointBase` builds the host of the deployed handler (`_HANDLER`) before the snapshot. With
  `AwsWebAppEntryPointBase`, requests returned by `GetBeforeSnapshotRequests` run before the participants.
- `Amazon.Lambda.AspNetCoreServer` leaves the `?query` of such a warm-up request inside the path, so it may not match
  the route you expect: use warm-up routes without a query string.
- The `cold_start` tag of the request metrics starts over after each restore.

## Design decision: one function per trigger, composed

`APIGatewayProxyFunction` and its siblings bind the request and response types to the class, so a subclass of one
(the approach of `AwsWebAppEntryPointBase`) cannot also serve HTTP API 2.0 or ALB events: those need another function
instance and therefore another host. `AwsWebAppMultiTriggerEntryPointBase` derives from none of them. It holds one
lazily created function per trigger, each started with `StartupMode.FirstRequest` over the same `IWebAppStartup` and
the same host steps, so:

- a process builds exactly one host, for the trigger its handler string selects (checked by the unit tests, which
  invoke each trigger and count the hosts built);
- the host is built during the first invocation (or before a SnapStart snapshot) rather than in the constructor; a deployed function only ever invokes
  one handler, so the cost is the same cold start as the constructor-built host;
- response streaming is available, because each function exposes `EnableResponseStreaming`; the tests verify that an
  item flushed by the application reaches the response stream before the next one is produced.

The existing base class stays as it is, so current functions keep their handler string.

See the [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
