# Package Catalog

The packages are the **Infrastructure** and **Build Ecosystem** pillars of the [Anarchy I/O Toolkit platform](../README.md#the-three-pillars), each adoptable on its own. Every project under `src/` is one package. Its package ID, assembly name and root namespace are all `Anarchy.Toolkit.<project name>` (`src/Core.Events/` → `Anarchy.Toolkit.Core.Events`). Each package's README, linked below, is also displayed on NuGet.org.

![Stacked modular blocks forming layers, flat outline illustration, dark background with red-orange accent, wide banner](../assets/images/headers/packages.png)

> **New here?** The [`anarchy-toolkit` CLI tool](Automation.Build.Cli/README.md) and the [`Automation.Build`](Automation.Build/README.md) build components are the quickest way in; see [Getting Started](../getting-started/README.md).
{: .notice--primary}

Packages are grouped by [layer](../guides/architecture.md): a package may depend only on its own layer or the layers below it, and, in this repository, within a layer mostly on its name ancestors (`Runtime.Web.MockServer.Ui` on `Runtime.Web.MockServer`), with a few listed exceptions checked by `make check_package_hierarchy`. The [dependency map](../guides/architecture.md#dependency-map) draws these references.

Every package is published to NuGet.org under the [`anarchy-io` profile](https://www.nuget.org/profiles/anarchy-io); the 📦 next to each name opens its NuGet.org page.

**Legend:** **[Abs]** abstractions only · **[Impl]** concrete implementation. *Depends on* lists sibling toolkit packages only (framework and NuGet dependencies are omitted; see [Third-party dependencies](third-party-dependencies.md) for the libraries a package brings that its name does not announce).

## Which package do I need?

Packages that share a family name are split by role. The parent holds what every provider shares; the suffix or sibling adds one concern. Pick by what your project does.

| If you need... | Install | Notes |
|---|---|---|
| The build and command-line operations as a library: scaffolding, layering checks, release versioning and notes, Git hooks, boilerplate | [`Automation`](Automation/README.md) | Referenced by the two packages below; reference it directly only to write your own tooling on top. |
| Build targets for a solution (compile, lint, test, layering, pack, release, Docker) | [`Automation.Build`](Automation.Build/README.md) | Referenced from `build/_build.csproj`; brings `Automation`. |
| The `anarchy-toolkit` command (`bootstrap`, `scaffold`, `config`, `skills install`) | [`Automation.Build.Cli`](Automation.Build.Cli/README.md) | A .NET global tool, not a project reference; it uses `Automation` and `Automation.Build`. Preferences are optional. |
| Relational persistence for an application: unit of work, repository bases, policies, health reports | [`Infrastructure.Persistence.Db.Postgres`](Infrastructure.Persistence.Db.Postgres/README.md), [`.Oracle`](Infrastructure.Persistence.Db.Oracle/README.md) or [`.Mysql`](Infrastructure.Persistence.Db.Mysql/README.md) | One provider package per database; each brings `Infrastructure.Persistence.Db`. Reference `Infrastructure.Persistence.Db` itself only to write a new provider. |
| Integration tests against a real database | [`Testing.Db.Postgres`](Testing.Db.Postgres/README.md), [`.Oracle`](Testing.Db.Oracle/README.md) or [`.Mysql`](Testing.Db.Mysql/README.md) | Test projects only; one per provider, matching the persistence package. They bring `Testing.Db` (shared cleanup and mapping helpers). |
| Represent domain events as CloudEvents | [`Infrastructure.Messaging.CloudEvents`](Infrastructure.Messaging.CloudEvents/README.md) | Transport-independent mapping and structured JSON; delivery is a separate concern. |
| Store events and define a transactional outbox in a relational database | [`Infrastructure.Persistence.Db.Events`](Infrastructure.Persistence.Db.Events/README.md) | Add it next to a provider package; applications implement outbox repositories, and generic `Infrastructure.Persistence.Db` stays business-neutral. |
| Publish messages to Kafka | [`Infrastructure.Messaging.Kafka`](Infrastructure.Messaging.Kafka/README.md) | Kafka publisher and inbound mapping over the broker-neutral contracts; use [`Testing.Kafka`](Testing.Kafka/README.md) for fixtures and broker-backed consumers. |
| Logs and metrics through `AppTelemetry`, with whatever logging providers and OpenTelemetry exporters you register | [`Core.Telemetry`](Core.Telemetry/README.md) | Already brought by `Bootstrap`, `Runtime.Web` and `Runtime.Workers`. No Serilog or vendor dependency. |
| Serilog as your logging provider, console defaults for a tool, the correlation or structured-exception enrichers, log-based metrics | [`Infrastructure.Telemetry.Serilog`](Infrastructure.Telemetry.Serilog/README.md) | Optional, on top of `Core.Telemetry`. Skip it if you use the Microsoft providers or OpenTelemetry alone. |
| Run on AWS: KMS secrets, Secrets Manager, the Parameter Store, Lambda jobs or Lambda APIs | [`Bootstrap.Aws`](Bootstrap.Aws/README.md), [`Runtime.Aws`](Runtime.Aws/README.md), [`Runtime.Web.Aws`](Runtime.Web.Aws/README.md) | Opt-in: `Bootstrap`, `Runtime` and `Runtime.Web` reference no AWS SDK. Opt into KMS secrets with `ModuleLibConfiguration.WithSecretManagement(new ModuleAwsSecretManagement())`; test Lambda APIs with [`Testing.Runtime.Web.Aws`](Testing.Runtime.Web.Aws/README.md). |
| An OpenAPI document and Swagger UI for a REST API | [`Runtime.Web.Swagger`](Runtime.Web.Swagger/README.md) | Opt-in: `Runtime.Web` references neither Swashbuckle nor Microsoft.OpenApi. |
| Call an API protected by Microsoft Entra ID with certificate credentials | [`Infrastructure.Http.Msal`](Infrastructure.Http.Msal/README.md) | Opt-in: keeps MSAL out of `Infrastructure.Http`. |
| Send toolkit metrics to a DogStatsD-compatible receiver | [`Infrastructure.Telemetry.StatsD`](Infrastructure.Telemetry.StatsD/README.md) | Optional recorder; configure the endpoint and choose histograms or distributions. |
| Share typed snapshots written by a job and read by APIs | [`Infrastructure.Caching.Redis`](Infrastructure.Caching.Redis/README.md) or [`.DynamoDb`](Infrastructure.Caching.DynamoDb/README.md) | One package per shared store; each brings `Infrastructure.Caching` (`ISnapshotCache<T>` over `HybridCache`). Reference `Infrastructure.Caching` alone for a process-local cache; add `Runtime.Workers.Caching` for the job that refreshes them. |

Each row's packages work without the others. See [Observability](../guides/observability.md) for how the telemetry packages fit together.

### Not in the toolkit

Some concerns are deliberately left out. Use these instead:

| Concern | Use |
|---|---|
| Retries, circuit breakers and hedging for HTTP clients | [`Microsoft.Extensions.Http.Resilience`](https://learn.microsoft.com/dotnet/core/resilience/http-resilience), chained on the client builder (see [`Infrastructure.Http`](Infrastructure.Http/README.md#client-configuration-and-handler-order)). |
| OAuth client-credentials (secret-based) authentication for outgoing calls | Your own `DelegatingHandler` or an OIDC client library; `Infrastructure.Http.Msal` covers Microsoft Entra ID with certificates only. |
| A fake identity provider for tests | A test double of your own, or [MockServer](../guides/mock-server.md) expectations for the token endpoint. |
| OpenTelemetry exporters | The OpenTelemetry packages, configured by the application ([Observability](../guides/observability.md#opentelemetry-and-otlp-preferred)). |
| Deploying and provisioning (infrastructure as code such as AWS CDK, Terraform or CloudFormation, release pipelines) | Your own tooling in a release host beside `build/` or in your own `.mk` files; the toolkit builds and publishes packages and images only ([ADR 0011](../decisions/0011-fallout-build.md)). |
| Tests that run against an already deployed environment | A test project or make target of your own (the end-to-end kind pointed at a base URL read from configuration); the test kits cover in-process, local-resource and mock-server runs only. |
| Feature flags | A feature-management library of your choice. |
| Strongly typed IDs | A source generator or library of your choice. |
| An outbox relay (reading the outbox and publishing) | Your own job; `Infrastructure.Persistence.Db.Events` provides the outbox contracts and records only. |
| A dependency-injection container other than Microsoft's | Modules only touch `IServiceCollection`, which other containers can populate from. |
| Target frameworks other than .NET 10 | None: every package targets `net10.0` only. |

Where each cross-cutting concern lives: health in `Core.Health` (endpoints in `Runtime.Web` and `Runtime.Workers`), telemetry in `Core.Telemetry` (backends in `Infrastructure.Telemetry.*`), correlation in `Infrastructure.CorrelationId`, outgoing HTTP in `Infrastructure.Http`, messaging in `Core.Messaging.Abstractions` and `Infrastructure.Messaging.*`, settings and secrets in `Bootstrap` and `Bootstrap.Aws`, caching in `Infrastructure.Caching.*`, and test kits in `Testing.*`.

### Renamed packages

Packages renamed in earlier releases keep their history in the release notes of the new ID, and new releases are published only under the new ID (all prefixed `Anarchy.Toolkit.`):

| Old package ID | Current package ID |
|---|---|
| `Build.Cli` | `Automation` |
| `Build.Fallout` (earlier `Build.Nuke`) | `Automation.Build` |
| `Build.Cli.Tool` | `Automation.Build.Cli` (tool command `anarchy-toolkit`) |
| `Configuration` | `Bootstrap` |
| `Hosting` | `Runtime` |
| `Hosting.Workers` | `Runtime.Workers` |
| `Web` | `Runtime.Web` |
| `Web.GraphQL`, `Web.MockServer`, `Web.MockServer.Ui`, `Web.Ui` | `Runtime.Web.GraphQL`, `Runtime.Web.MockServer`, `Runtime.Web.MockServer.Ui`, `Runtime.Web.Ui` |
| `Testing.Web` | `Testing.Runtime.Web` |
| `Infrastructure.Persistence.Mysql`, `.Oracle`, `.Postgres` | `Infrastructure.Persistence.Db.Mysql`, `.Oracle`, `.Postgres` |
| `Testing.Mysql`, `Testing.Oracle`, `Testing.Postgres` | `Testing.Db.Mysql`, `Testing.Db.Oracle`, `Testing.Db.Postgres` |
| `Core.Observability` | `Core.Telemetry` |

To switch, change the `PackageVersion` and `PackageReference` IDs (in `Directory.Packages.props` and the project files), update the `using` directives to the new namespaces (they follow the package ID), build, and refresh the dependency map with `make dependency_map`. NUKE is the build engine's predecessor; `make nuke` remains only as a compatibility alias of `make anarchy`.

## Core: domain and application abstractions

| Package | Purpose | Depends on |
|---|---|---|
| [`Core`](Core/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Core "Anarchy.Toolkit.Core on NuGet.org") | Generic helpers and extensions (`StringExtensions`, `EnumExtensions`, `DateHelper`, JSON converters, …; extensions under `Extensions/` in the namespace of the type they extend, helpers under `Helpers/<Subject>/`), the exception primitives, the `IEntity`/`IPersistedEntity`/`IDeepCloneableEntity` markers, the keyed client-resolver pattern (`IClientResolver<T>`, `KeyedClientResolverBase<T>`) and the DI module contract (`IDependencyInjectionModule`, `UseModule<T>()` and `UseModule(module)`). | — |
| [`Core.Telemetry`](Core.Telemetry/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Core.Telemetry "Anarchy.Toolkit.Core.Telemetry on NuGet.org") **[Impl]** | Provider-neutral telemetry on the standard Microsoft logging and .NET metrics APIs: `ICoreTelemetry` (`ILogger` and `IMetricRecorder`), `AppTelemetry` (call sites, standard metric names, timers, monitored actions, log helpers, `LogContext` scopes), `AddCoreTelemetry()` and `ModuleTelemetryBase`. No Serilog or vendor dependency. | Core |
| [`Core.Events`](Core.Events/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Core.Events "Anarchy.Toolkit.Core.Events on NuGet.org") | In-process pub/sub (`ILocalEvent`, `ILocalEventHandler<T>`, `LocalEventBus` + `AddLocalEventBus`) and the generic event pipeline (`EventEnvelopeBase`, `DomainEventEnvelope`/`PersistedDomainEvent`, `DomainEventProcessorBase<T>`, `DomainEventHandlerDispatcher<T>`, `EventEnvelopeParser`). | Core, Core.Telemetry, Core.Messaging.Abstractions |
| [`Core.Messaging.Abstractions`](Core.Messaging.Abstractions/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Core.Messaging.Abstractions "Anarchy.Toolkit.Core.Messaging.Abstractions on NuGet.org") **[Abs]** | Broker-neutral `IMessageBrokerPublisher`, the `InboundMessage`/`OutboundMessage` broker messages and the generic `OutboundMessageBuilder`. This is the extension point for other transports. | Core |
| [`Core.Persistence.Abstractions`](Core.Persistence.Abstractions/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Core.Persistence.Abstractions "Anarchy.Toolkit.Core.Persistence.Abstractions on NuGet.org") **[Abs]** | Unit of work, async-local flow context, storage policy, repository contracts and exceptions. | Core |
| [`Core.Health`](Core.Health/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Core.Health "Anarchy.Toolkit.Core.Health on NuGet.org") **[Abs]** | The health model every endpoint shares: service health reports (`IHealthCheck`, `HealthCheckBase` for timed, exception-safe checks), `HealthCheckOutcome`, `HealthCheckReport` (`RunAsync(reports)` runs them in parallel) and `ExceptionReport`; plus `IBuildMetadata` and `ApplicationRunbookUriAttribute`. | Core |

## Infrastructure: adapters to external systems

| Package | Purpose | Depends on |
|---|---|---|
| [`Infrastructure.Http`](Infrastructure.Http/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Http "Anarchy.Toolkit.Infrastructure.Http on NuGet.org") | HTTP repository and client plumbing: `HttpRepositoryBase`/`ScopedHttpRepositoryBase`, handlers (timeout) and client configuration. | Core, Core.Telemetry |
| [`Infrastructure.Http.Msal`](Infrastructure.Http.Msal/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Http.Msal "Anarchy.Toolkit.Infrastructure.Http.Msal on NuGet.org") | Opt-in Microsoft Entra ID (MSAL) certificate client-credentials authentication: `MsalCertificateAuthenticationHandler`, `MsalCertificateHttpClientConfiguration` and its settings. | Infrastructure.Http |
| [`Infrastructure.Persistence.Db`](Infrastructure.Persistence.Db/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Persistence.Db "Anarchy.Toolkit.Infrastructure.Persistence.Db on NuGet.org") **[Impl]** | The provider-agnostic relational layer: the `IDbDialect` provider contract, unit of work, connection pool, resilience policy and retry builder, connection-string and options bases, repository bases (`Db{Reader,Writer,BatchWriter}RepositoryBase<TConnection, TDialect, …>`), `DescriptionEnumTypeHandler` and database health reports. Business-neutral: no business-event or outbox code. It keeps `Core.Events` for generic transaction lifecycle notifications over the local event bus. See [Database Providers](../guides/database-providers.md). | Core, Core.Telemetry, Core.Persistence.Abstractions, Core.Events, Core.Health |
| [`Infrastructure.Persistence.Db.Events`](Infrastructure.Persistence.Db.Events/README.md) **[Impl]** | Database event-store bases and Outbox contracts and records, event-type lookups and `RolledBackTransactionEventHandler` (service namespace). Applications implement the outbox and its delivery guarantees. See [ADR 0007](../decisions/0007-events-persistence-package.md). | Core, Core.Telemetry, Core.Persistence.Abstractions, Core.Events, Infrastructure.Persistence.Db |
| [`Infrastructure.Persistence.Db.Postgres`](Infrastructure.Persistence.Db.Postgres/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres "Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres on NuGet.org") **[Impl]** | Npgsql adapter: `PostgresDbDialect`, connection string, pool, unit of work, resilience, `PostgresDb*RepositoryBase` aliases, health reports and `ModulePostgres`. | Core, Core.Telemetry, Infrastructure.Persistence.Db |
| [`Infrastructure.Persistence.Db.Oracle`](Infrastructure.Persistence.Db.Oracle/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle "Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle on NuGet.org") **[Impl]** | ODP.NET (`Oracle.ManagedDataAccess.Core`) adapter: `OracleDbDialect`, connect-descriptor connection string, pool with per-connection command timeout and session time zone, unit of work, resilience, `OracleDb*RepositoryBase` aliases, health reports and `ModuleOracle`. | Core, Core.Telemetry, Infrastructure.Persistence.Db |
| [`Infrastructure.Persistence.Db.Mysql`](Infrastructure.Persistence.Db.Mysql/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql "Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql on NuGet.org") **[Impl]** | MySqlConnector adapter: `MysqlDbDialect`, connection string, pool, unit of work, resilience, repository bases, health reports and `ModuleMysql`. | Core, Core.Telemetry, Infrastructure.Persistence.Db |
| [`Infrastructure.Messaging.Aws`](Infrastructure.Messaging.Aws/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Messaging.Aws "Anarchy.Toolkit.Infrastructure.Messaging.Aws on NuGet.org") **[Impl]** | SNS and SQS publishers (`AddSnsMessageBroker`, `AddSqsMessageBroker` and their modules) over shared publisher and request-builder bases, an inbound mapper with `BeginCorrelationScope` (the consumer's correlation entry point) and compression. | Core, Core.Telemetry, Core.Messaging.Abstractions, Infrastructure.CorrelationId |
| [`Infrastructure.Messaging.CloudEvents`](Infrastructure.Messaging.CloudEvents/README.md) **[Impl]** | Injectable CloudEvents 1.0 mapper for event envelopes (`AggregateType`, `Subject`, `Type`, `Time`, `Data`, `CustomAttributes`) with overridable per-property methods and AWS SNS/SQS interop; independent of transport and outbox. No lossless or delivery guarantees. | Core.Events |
| [`Infrastructure.Messaging.Kafka`](Infrastructure.Messaging.Kafka/README.md) **[Impl]** | Apache Kafka publisher and inbound mapping over `Core.Messaging.Abstractions`; applications own consumer loops, offsets, retries and deduplication policy. | Core.Messaging.Abstractions, Core.Telemetry |
| [`Infrastructure.Telemetry.Serilog`](Infrastructure.Telemetry.Serilog/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Telemetry.Serilog "Anarchy.Toolkit.Infrastructure.Telemetry.Serilog on NuGet.org") **[Impl]** | Optional Serilog integration for `Core.Telemetry`: Serilog as one more logging provider (`AddSerilogTelemetry`), console defaults for tools, the correlation-ID and structured-exception enrichers and opt-in log-based metrics. No AWS or vendor dependency. | Core.Telemetry, Infrastructure.CorrelationId |
| [`Infrastructure.Telemetry.StatsD`](Infrastructure.Telemetry.StatsD/README.md) **[Impl]** | Optional DogStatsD recorder for `Core.Telemetry`: caller-configured client, histograms or distributions, DI and module registration. | Core.Telemetry |
| [`Infrastructure.Caching`](Infrastructure.Caching/README.md) **[Impl]** | Typed snapshot cache over `HybridCache`: `CacheSnapshot<T>`, `ISnapshotCache<T>` with a read-only `GetAsync` (a miss returns null and stores nothing), per-type `SnapshotCacheOptions<T>` (key, expirations, maximum age), `SnapshotFreshnessHealthCheck<T>` and `AddSnapshotCache<T>`. The shared layer is any registered `IDistributedCache`. | Core.Health, Core.Telemetry |
| [`Infrastructure.Caching.Redis`](Infrastructure.Caching.Redis/README.md) **[Impl]** | `ModuleRedisCache`: Microsoft's StackExchange Redis `IDistributedCache` as the snapshot caches' shared layer, with caller-supplied options. | Core, Infrastructure.Caching |
| [`Infrastructure.Caching.DynamoDb`](Infrastructure.Caching.DynamoDb/README.md) **[Impl]** | `ModuleDynamoDbCache`: AWS's DynamoDB `IDistributedCache` provider as the snapshot caches' shared layer, with caller-supplied options. | Core, Infrastructure.Caching |
| [`Infrastructure.CorrelationId`](Infrastructure.CorrelationId/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.CorrelationId "Anarchy.Toolkit.Infrastructure.CorrelationId on NuGet.org") **[Impl]** | Provider-neutral correlation and attempt IDs: async-local `CorrelationContext`, the `UseCorrelationId()` ASP.NET Core middleware (`X-Correlation-Id`/`X-Attempt-Id` headers by default), `CorrelationContext.BeginScope(...)` for workers and consumers (`ILogger` scope plus activity tags), `CorrelationMessageEnricher` for outbound broker-neutral messages and `ModuleCorrelationId`. | Core, Core.Messaging.Abstractions |

## Bootstrap: settings, secrets and telemetry bootstrap

| Package | Purpose | Depends on |
|---|---|---|
| [`Bootstrap`](Bootstrap/README.md) | Settings and secrets, and `ModuleTelemetry`, which registers `AppTelemetry`, the metric recorder and the correlation context and takes the application's own `ModuleTelemetryBase`; `ModuleLibConfiguration<TAppSettingsDiModule, TAppSettings>` combines them. Remote secret management is opt-in through `WithSecretManagement`. No AWS dependency. | Core, Core.Telemetry, Infrastructure.CorrelationId |
| [`Bootstrap.Aws`](Bootstrap.Aws/README.md) **[Impl]** | Opt-in AWS configuration: `IAwsAppSettings`/`AwsSettings`, KMS secret management (`ModuleAwsSecretManagement`, passed to `ModuleLibConfiguration.WithSecretManagement`), `GetAwsSecretValue` (Secrets Manager), `AddAwsSystemsManagerParameterStore` and the X-Ray trace id context (`IAmazonRequestContext`, `ModuleAwsRequestContext`). | Core, Bootstrap |

## Runtime: running processes, APIs and UIs

| Package | Purpose | Depends on |
|---|---|---|
| [`Runtime`](Runtime/README.md) | The `IStartup` contract and `UseStartup<TStartup>(appRunnerType)`, startups and entry points for jobs and workers (`JobStartupBase`, `JobEntryPointBase`, `WorkerEntryPointBase`, `AppHostBuilder`) with an overridable `ConfigureAppConfiguration` hook, and `DiFactory<TAppSettingsDiModule, TAppSettings>.Build(...)`. | Core, Bootstrap |
| [`Runtime.Workers`](Runtime.Workers/README.md) **[Impl]** | `WorkerBase`, `MonitoredWorkerBase`, `ResilientWorkerBase`, `HeartbeatWorker` and the workers' self-hosted health API (`/health/instance`, `/health/services`, `/health/status`) through `AddServiceHealthCheckWorker(assembly)` or `ModuleApplicationHealth`. | Core, Bootstrap, Core.Telemetry, Core.Health, Infrastructure.CorrelationId |
| [`Runtime.Workers.Caching`](Runtime.Workers.Caching/README.md) **[Impl]** | The snapshot refresher: `ISnapshotLoader<T>` and `AddSnapshotLoader<T, TLoader>` register a loader per snapshot type, loaded by one `ResilientWorkerBase` worker on an interval, in parallel and each with its own timeout; it preloads on start, keeps the last good snapshot on failure and adds each snapshot's freshness health check. | Core.Telemetry, Infrastructure.Caching, Runtime.Workers |
| [`Runtime.Cli`](Runtime.Cli/README.md) | Console applications: `CliEntryPoint.RunAsync<TStartup>(args)` composes `ICliCommand`s from a dependency-injection module (`AddCli`, `AddCliCommand<TCommand>`, `ModuleCli`) and dispatches them with `--help` and `CliExitCode`s; `IWizardPrompter` and its Spectre.Console implementation `SpectreWizardPrompter` for guided prompts. | Core |
| [`Runtime.Aws`](Runtime.Aws/README.md) **[Impl]** | Opt-in AWS Lambda hosting for jobs and event handlers: `LambdaJobEntryPointBase`, whose `BeginInvocation()` carries the invocation's X-Ray trace id into `AmazonRequestContext`. | Runtime, Bootstrap.Aws |
| [`Runtime.Web`](Runtime.Web/README.md) | REST API pipeline: startups and entry points (`RestApiWebAppStartupBase`, `WebAppEntryPoint`), middleware, JWT bearer authentication with scope policies (`RequireScope`), JSON converters, validation attributes and the health controller. No Swagger and no AWS dependency. | Runtime, Infrastructure.Http, Core.Health, Core.Persistence.Abstractions, Core.Telemetry |
| [`Runtime.Web.Aws`](Runtime.Web.Aws/README.md) **[Impl]** | Opt-in AWS Lambda hosting for REST APIs: `AwsWebAppMultiTriggerEntryPointBase` (API Gateway REST and HTTP API 2.0, ALB, response streaming) and `AwsWebAppEntryPointBase` (REST), both flushing buffered metrics per invocation, the `X-Amzn-Trace-Id` middleware (`UseAmazonTraceId()`, added by the Lambda entry point) and `AspNetCoreServerHelper`. | Runtime.Web, Bootstrap.Aws, Core.Telemetry |
| [`Runtime.Web.Swagger`](Runtime.Web.Swagger/README.md) | Opt-in Swagger/OpenAPI for REST APIs: `AddToolkitSwagger` (OpenAPI 3.2 document with the OAuth2 scheme, authorization and `Accept-Encoding` filters and runtime description, plus the themed Swagger UI at `/swagger`), `AddToolkitSwaggerGen`/`UseToolkitSwagger` for custom pipelines, and `SwaggerThemeOptions`. | Runtime.Web |
| [`Runtime.Web.GraphQL`](Runtime.Web.GraphQL/README.md) | Generic GraphQL wiring (`AddToolkitGraphQl<TSchema>`, `UseToolkitGraphQl<TSchema>`, `SchemaBase`, `GraphQlRoutes`). | Core |
| [`Runtime.Web.Ui`](Runtime.Web.Ui/README.md) | Interactive-server Blazor pipeline: `AddToolkitUi`/`UseToolkitUi` on any host or `UiWebAppStartupBase`, an opt-in cookie-session OAuth login against an application-supplied environment catalog, `UiApiClientBase` for downstream APIs and reusable components. Only domain-free plumbing: pages, API clients and environment URLs belong to the application. See [Building UIs](../guides/building-uis.md). | Core.Telemetry, Runtime.Web |
| [`Runtime.Web.MockServer`](Runtime.Web.MockServer/README.md) | HTTP mock server for integration and end-to-end tests: MockServer-compatible JSON expectations, consumer middlewares (`MockServerEntryPoint.RunAsync(args, …)`), request recording to JSON lines, a `/__mock` control API, verbosity levels and port `6001` or the next free one. Run by `IMockServerBuild`, by hand, or in-process with `MockServerHost`. Keeps an in-memory log (`/__mock/logs`) and lists its middlewares (`/__mock/middlewares`). | Core |
| [`Runtime.Web.MockServer.Ui`](Runtime.Web.MockServer.Ui/README.md) | Browser UI for the mock server at `/__mock/ui`, built on `Runtime.Web.Ui`: loaded expectations (with reload), received requests, plugged-in middlewares and a live log. Standalone executable, or `UseUi()` in a host of your own; `--no-ui` (or `UI=false` with the Make targets) turns it off. | Runtime.Web.MockServer, Runtime.Web.Ui |

## Automation: build tooling

At the top of the chain, so nothing that ships can depend on it. Fallout is the current build engine behind these packages; the public surface is the build components, the operations and the CLI.

| Package | Purpose | Depends on |
|---|---|---|
| [`Automation`](Automation/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Automation "Anarchy.Toolkit.Automation on NuGet.org") | The build and command-line operations behind the components and the tool: optional automation preferences, scaffolding, layering checks, releases, Git hooks, and the distributed Makefile, scripts and agent skills. | Core |
| [`Automation.Build`](Automation.Build/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Automation.Build "Anarchy.Toolkit.Automation.Build on NuGet.org") | Anarchy build components, the MTP-aware test runner, packaging and local automation, including preference targets. See [Anarchy Automation Builds](../guides/automation-builds.md). | Automation, Infrastructure.Telemetry.Serilog |
| [`Automation.Build.Cli`](Automation.Build.Cli/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Automation.Build.Cli "Anarchy.Toolkit.Automation.Build.Cli on NuGet.org") | The `anarchy-toolkit` .NET global tool: `bootstrap`, `scaffold` and explicit preference editing for the optional root overrides file. | Automation, Automation.Build, Runtime.Cli; build-order references to the packages it scaffolds (Bootstrap, Runtime, Runtime.Aws, Runtime.Web, Runtime.Web.Aws, Runtime.Web.Swagger, Runtime.Web.Ui, Runtime.Web.MockServer.Ui, Testing, Testing.Runtime.Web, Testing.MockServer) |

## Testing kits: reusable test helpers

Outside the layer chain: they may reference any layer, but no production package may reference them. See [Testing Conventions](../conventions/testing.md).

| Package | Purpose | Depends on |
|---|---|---|
| [`Testing`](Testing/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Testing "Anarchy.Toolkit.Testing on NuGet.org") | `TestCaseBase`, `TestHelper`, `EntityFixtureBase`, in-memory telemetry, and provider-neutral fakes for host lifetime and HTTP message handling. | Core, Core.Telemetry, Bootstrap |
| [`Testing.Core`](Testing.Core/README.md) | Shared event/messaging fixtures and handler mockers, plus health-check and build-metadata fakes for Core contracts. | Core.Events, Core.Health, Core.Messaging.Abstractions |
| [`Testing.Db`](Testing.Db/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db "Anarchy.Toolkit.Testing.Db on NuGet.org") | `DbTestHelper`, `DbOptionsMapper`, and provider-neutral recording connection/transaction and test dialect doubles. | Bootstrap, Infrastructure.Persistence.Db |
| [`Testing.Db.Postgres`](Testing.Db.Postgres/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db.Postgres "Anarchy.Toolkit.Testing.Db.Postgres on NuGet.org") | `PostgresHelper`/`SingletonPostgresHelper`, `PostgresOptionsMapper` and enum type handlers. | Core.Telemetry, Testing, Testing.Db, Infrastructure.Persistence.Db.Postgres |
| [`Testing.Db.Oracle`](Testing.Db.Oracle/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db.Oracle "Anarchy.Toolkit.Testing.Db.Oracle on NuGet.org") | `OracleHelper`/`SingletonOracleHelper`, `OracleOptionsMapper` and enum type handlers. | Core.Telemetry, Testing, Testing.Db, Infrastructure.Persistence.Db.Oracle |
| [`Testing.Db.Mysql`](Testing.Db.Mysql/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Db.Mysql "Anarchy.Toolkit.Testing.Db.Mysql on NuGet.org") | `MysqlHelper`/`SingletonMysqlHelper`, `MysqlOptionsMapper`, `IMysqlAppSettings`, enum type handlers and table cleanup. | Core.Telemetry, Testing, Testing.Db, Infrastructure.Persistence.Db.Mysql |
| [`Testing.Aws`](Testing.Aws/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.Aws "Anarchy.Toolkit.Testing.Aws on NuGet.org") | AWS-specific tests: SNS/SQS client mockers for unit tests, helpers for Moto or AWS integration tests, `SqsMessageFixture` and `LambdaContextFixture`. | Testing, Bootstrap.Aws, Infrastructure.Messaging.Aws |
| [`Testing.Kafka`](Testing.Kafka/README.md) | Kafka producer mocker and message fixture for unit tests, plus a real consumer helper for Kafka-compatible brokers. | Infrastructure.Messaging.Kafka |
| [`Testing.Runtime.Web`](Testing.Runtime.Web/README.md) | `RestApiTestCaseBase<TStartup, TAppSettings>` (native pipeline) and `MockAuthorizationToken<TAppSettings>(scopes)`. | Testing, Runtime.Web |
| [`Testing.Runtime.Web.Aws`](Testing.Runtime.Web.Aws/README.md) | `AwsRestApiTestCaseBase<TStartup, TAppSettings>` (native and Lambda pipelines), `TestableLambdaEntrypoint`, API Gateway (REST and HTTP API 2.0) and ALB request conversion, `InvokeAsync(request, LambdaTrigger)` and response assertions. | Testing.Runtime.Web, Runtime.Web.Aws |
| [`Testing.MockServer`](Testing.MockServer/README.md) [📦](https://www.nuget.org/packages/Anarchy.Toolkit.Testing.MockServer "Anarchy.Toolkit.Testing.MockServer on NuGet.org") | `MockServerClient` for the mock server's control API, received-request assertions (`AssertReceivedAsync`, `ShouldHaveReceived`), `RecordedRequestsFile` and `MockServerFixture`, which connects to `MOCKSERVER_URL` or spawns a `MockServerProcess`. | Testing, Runtime.Web.MockServer |
| [`Testing.Automation`](Testing.Automation/README.md) | `PresetVerificationRun`: bootstraps and scaffolds a solution with a preset through the `anarchy-toolkit` CLI, checks layering, builds every host and probes its health against a fake Systems Manager endpoint; plus `FakeParameterStore`, `FreePorts`, `LambdaRunner`, `HealthProbe` and `ProcessRunner`. | None (drives the CLI and generated hosts as processes) |
