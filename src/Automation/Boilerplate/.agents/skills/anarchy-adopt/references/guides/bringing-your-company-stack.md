# Bringing Your Company Stack

The toolkit is [vendor-neutral](https://anarchy-io.github.io/anarchy-toolkit/decisions/#values): it ships no [Datadog](https://www.datadoghq.com/) or New Relic SDK, no company auth service, no deployment tool. Every organization adds those once, through extension points, and every solution of that organization reuses them. This guide lists the extension points and where the code goes.

## Where company code lives

Keep it in your own libraries, in the layer it belongs to, under a folder named after the company:

```text
src/Library/
├── Infrastructure/Acme/     metric recorders, auth handlers, correlation propagation
└── Bootstrap/Acme/          ModuleAcmeConfiguration, AcmeTelemetryModule, config sources
```

Once two solutions need it, move it to a shared internal package (`Acme.Toolkit.*`) on your private feed. Until then, copying it with an `// Origin: <repo>/<path>` header keeps track of where each copy came from.

## Extension points

| Concern | Extension point | Guide |
|---|---|---|
| Logging providers (Serilog, JSON console, a vendor's provider) | Register them in a `ModuleTelemetryBase` (`RegisterCoreTelemetry`), or with `AddLogging(...)` / `AddSerilogTelemetry(...)` | [Observability](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html#your-companys-setup) |
| Metrics and traces backend (Datadog, New Relic, [Prometheus](https://prometheus.io/), CloudWatch) | An OpenTelemetry OTLP exporter listening to `CoreTelemetry.InstrumentationName`, configured with `OTEL_EXPORTER_OTLP_*` | [Observability](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html#datadog-and-new-relic) |
| A metrics client the exporter cannot reach | Your own `IMetricRecorder` registered in DI, or a decorator around the default; with DogStatsD, call `AddStatsDTelemetry` once in your telemetry module and register the decorator right after it | [Observability](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html#decorating-the-recorder) |
| Vendor events (Datadog Events, New Relic custom events) | A logging provider or log exporter that maps the toolkit's structured log events (stable `EventId`) | [Observability](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html#notable-events) |
| Log property names, correlation headers and message attributes | `CorrelationIdOptions` passed to `ModuleTelemetry` / `ModuleCorrelationId`; outgoing propagation with `.AddCorrelationId()` on an `IHttpClientBuilder` and `AddCorrelationMessageEnricher()` for SNS, SQS and Kafka | [Observability](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html#options) |
| Health contract (paths, body, status codes) | `HealthEndpointOptions` and your own `IHealthResponseWriter`, registered before the toolkit's default | [Core.Health](https://anarchy-io.github.io/anarchy-toolkit/packages/Core.Health/) |
| Environment names | `AppEnvironments.Configure` / `Attach` in the entry point's host-builder hook | [Environments](#environments) |
| Any toolkit service | Register yours before the toolkit module, or `Replace` after it | [Dependency Injection](https://anarchy-io.github.io/anarchy-toolkit/conventions/dependency-injection.html#overriding-a-toolkit-registration) |
| Configuration sources and secrets | `ConfigureAppConfiguration` hooks on the hosts; a remote secret store through `ModuleLibConfiguration.WithSecretManagement(...)` (secrets stay in memory locally). On AWS, the opt-in `Bootstrap.Aws` package adds SSM Parameter Store (`AddAwsSystemsManagerParameterStore`), Secrets Manager (`GetAwsSecretValue`) and KMS (`ModuleAwsSecretManagement`) | [Runtime](https://anarchy-io.github.io/anarchy-toolkit/packages/Runtime/), [Bootstrap.Aws](https://anarchy-io.github.io/anarchy-toolkit/packages/Bootstrap.Aws/) |
| Outbound auth (token handlers) | A [`DelegatingHandler`](https://learn.microsoft.com/dotnet/api/system.net.http.delegatinghandler) registered in your own module; for Microsoft Entra ID with certificate credentials, the opt-in `MsalCertificateHttpClientConfiguration<TClient>` | [Infrastructure.Http](https://anarchy-io.github.io/anarchy-toolkit/packages/Infrastructure.Http/), [Infrastructure.Http.Msal](https://anarchy-io.github.io/anarchy-toolkit/packages/Infrastructure.Http.Msal/) |
| Inbound auth in tests | Mock-server expectations for your identity provider and an unsigned-token handler in test settings | [Mock Server](https://anarchy-io.github.io/anarchy-toolkit/guides/mock-server.html#sharing-mocks-across-solutions) |
| Private NuGet feeds | `nuget.config` with package source mapping; login scripts as extra make targets | [Anarchy automation builds](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-builds.html) |
| Hosting on AWS Lambda | `LambdaJobEntryPointBase<TStartup>` (`Runtime.Aws`) for jobs, `AwsWebAppEntryPointBase<TStartup>` (`Runtime.Web.Aws`) for APIs; `UseAmazonTraceId()` for containers behind an AWS load balancer | [Runtime.Aws](https://anarchy-io.github.io/anarchy-toolkit/packages/Runtime.Aws/), [Runtime.Web.Aws](https://anarchy-io.github.io/anarchy-toolkit/packages/Runtime.Web.Aws/) |
| Deployment ([CodeDeploy](https://aws.amazon.com/codedeploy/), Lambda zips, your deploy tool) | A separate release build next to `build/`, with its own make targets | [ADR 0011](https://anarchy-io.github.io/anarchy-toolkit/decisions/0011-fallout-build.html) |
| Deployment and infrastructure as code | Your own `.mk` files and a separate release host; the toolkit does not deploy or provision | [ADR 0011](https://anarchy-io.github.io/anarchy-toolkit/decisions/0011-fallout-build.html), [Adopting an existing solution](adopting-existing-solution.md#anarchy-automation-next-to-your-pipeline) |
| Tests against a deployed environment | A test project or make target of your own, with the base URL read from configuration | [Testing](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html#end-to-end-tests) |
| Messaging transport | `Core.Messaging.Abstractions` defines the broker-neutral extension point. The toolkit supplies AWS SNS/SQS in `Infrastructure.Messaging.Aws` and Kafka in `Infrastructure.Messaging.Kafka`; applications still own consumer loops, offset/acknowledgement policy, retries and deduplication. | [Package Catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/#infrastructure-adapters-to-external-systems) |
| Pipeline-specific targets | Your own `.mk` files in `MAKE_EXTRA_TARGETS` | [Adopting an existing solution](adopting-existing-solution.md#anarchy-automation-next-to-your-pipeline) |

## Environments

The toolkit decides between local and remote behavior with `IHostEnvironment.IsLocal()` / `IsRemote()` from `Anarchy.Toolkit.Bootstrap`. By default only `Development` and `Local` (case-insensitive) are local; `Testing`, `Acceptance`, `Staging`, `Production`, any other name and a missing name are remote. Remote means: JWT signatures are validated, secrets come from the configured remote store instead of memory, the SSM Parameter Store source is read, and there is no developer exception page. `Development` is always local, and the framework's `IsDevelopment()` is separate: a custom local name does not enable `IsDevelopment()` features.

The deployment sets the environment name (`ASPNETCORE_ENVIRONMENT` or `DOTNET_ENVIRONMENT`). To make another name local, configure the classification in the entry point's host-builder hook (see below), not in a module: by the time modules run, configuration sources and secrets have already been chosen by `IsRemote()`.

```csharp
protected override void ConfigureHostBuilder(IHostBuilder builder)
{
    var options = new AppEnvironmentOptions();
    options.LocalEnvironments.Add("Workstation");
    AppEnvironments.Configure(options);
}
```

The first classification freezes the options; configuring different ones afterwards throws `AppEnvironmentsAlreadyEvaluatedException`, and configuring the same ones again is a no-op. `AppEnvironments.Attach(environment, options)` sets them for one host only, for several hosts in one process. See [Bootstrap](https://anarchy-io.github.io/anarchy-toolkit/packages/Bootstrap/).

## Host-builder hooks

Each entry point has a hook that runs before the toolkit first evaluates the environment, including in the configuration callbacks. Put environment options, extra configuration sources and logging setup there:

| Host | Hook | `HostKind` |
|---|---|---|
| Job (`JobEntryPointBase`) | override `ConfigureHostBuilder(IHostBuilder)` | `Job` |
| Worker (`WorkerEntryPointBase`) | override `ConfigureHostBuilder(IHostBuilder)`; systemd integration opts out with `new AppHostOptions { UseSystemd = false }` | `Worker` |
| Plain web host | `WebAppEntryPoint.RunWebHost<TStartup>(args, new WebHostOptions(), configureWebHostBuilder)`; `WebHostOptions` sets the local ports (5000/5001) | `Web` |
| Container web host | `WebAppEntryPoint.RunContainerWebHost<TStartup>(args, configureWebApplicationBuilder, configureAppConfiguration, options)`; `ContainerWebHostOptions` sets the port (`PORT`, else 3000) and the trusted forwarded-header proxies and networks | `Container` |
| Lambda API (`AwsWebAppEntryPointBase`) | override `ConfigureWebHostBuilder(IWebHostBuilder)`, called first in `Init` | `Lambda` |
| Lambda job (`LambdaJobEntryPointBase`) | override `ConfigureHostBuilder(IHostBuilder)` | `LambdaJob` |

The job, worker and Lambda hooks run from the base constructor, so they must not use the derived class's state. Every entry point registers an `IAppHostContext` with its `HostKind` before the startup's `ConfigureServices`, so a startup shared by several hosts can register host-specific services: `services.FindAppHostContext()?.Kind`, or the `HostContext` property of the startup bases.

For AWS, the SSM Parameter Store is one more configuration source in these hooks: `AddAwsSystemsManagerParameterStore(environment, paths, optional, reloadAfter)` reads explicit paths in order (later wins, `${env:NAME}` tokens resolved from environment variables), and the older overload reads the path from `PARAMETER_STORE_CONFIGURATION_PATH` or derives it from the entry assembly. Both are skipped in local environments and use the default AWS credential chain, so they work with Lambda and ECS task roles. See [Bootstrap.Aws](https://anarchy-io.github.io/anarchy-toolkit/packages/Bootstrap.Aws/).

## One module for all of it

Wrap the company's logging and metrics in one `ModuleTelemetryBase`, then the whole company stack in one module applied first by every application:

```csharp
public sealed class AcmeTelemetryModule : ModuleTelemetryBase
{
    protected override void RegisterCoreTelemetry(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddLogging(logging => logging.AddJsonConsole(options => options.IncludeScopes = true));
        services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddMeter(CoreTelemetry.InstrumentationName).AddOtlpExporter())
            .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation().AddOtlpExporter());
    }
}

public sealed class ModuleAcmeConfiguration : IDependencyInjectionModule
{
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment) =>
        services.UseModule(
            new ModuleLibConfiguration<ModuleAppSettings, AppSettings>(
                new ModuleTelemetry(new AcmeTelemetryModule(), _ => new CorrelationIdOptions { CorrelationIdHeaderName = "X-Request-Id" })),
            configuration,
            environment);
}
```

On AWS, chain `.WithSecretManagement(new ModuleAwsSecretManagement())` onto `ModuleLibConfiguration` to decrypt secrets with KMS in remote environments.

The destination (endpoint, API key, temporality) is the exporter's configuration, usually the `OTEL_EXPORTER_OTLP_*` environment variables, so the same module serves every environment. Keep keys in the host's secret store.

## Solution-wide settings and make targets from a preset

A [preset](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-preferences.html#presets) can ship two optional files through its `boilerplate` list, so new solutions pick them up without editing the generated files:

- `Directory.Build.local.props`, imported by the generated `Directory.Build.props` when it exists: add analyzers or version settings solution-wide.
- `scripts/make/extra/*.mk` (with the scripts they call): included by the Makefile after the distributed targets and listed by `make help`.

Neither has any effect when absent. Existing solutions receive the Makefile include through `make boilerplate_sync`.

To replace a packaged file instead, such as `scripts/console/banner.sh`, list it with `"overwrite": true` (`{ "source": "banner.sh", "target": "scripts/console/banner.sh", "overwrite": true }`). Bootstrap replaces the toolkit's copy, and `make boilerplate_sync` and `anarchy-toolkit upgrade` keep the preset's version. Packaged files that only the replaced file uses are left out too: replacing `banner.sh` means bootstrap and sync do not create `banner-compact.sh` and `banner-wide.sh` (existing copies keep syncing, and nothing is deleted). Earlier toolkit versions created them unless `preserve` listed them.

To keep other packaged files as the solution has them, list them in the manifest's `preserve`: bootstrap adds them to the solution's `boilerplate.preserve` preference unless they are already there.

| I want to ... | Do this |
|---|---|
| Add a new file | List it in `boilerplate`; it is kept when present. |
| Replace a packaged file | `"overwrite": true`. Bootstrap replaces it, and later `make boilerplate_sync` / `anarchy-toolkit upgrade` keep the preset's copy, provided the saved preset still resolves: keep the preset reference resolvable, or move the file to `boilerplate.preserve`. |
| Keep a packaged file as the solution has it | `preserve`. |
| Add content to a packaged managed file | There is no key to append outside its marker block. Ship a separate file and let the solution include it, for example a `scripts/make/extra/*.mk` file or `Directory.Build.local.props`; the packaged managed block keeps syncing. |

## Offering it back

A gap that isn't company-specific (a forwarding middleware for the mock server, a generic outbound authentication handler) belongs upstream: open an issue or a pull request on the toolkit.
