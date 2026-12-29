---
title: "Sharing a Foundation Across .NET Applications"
author: "Leandro Melão Medeiros"
series: "Building Anarchy"
chapter: 2
excerpt: >-
  An Orders API and a worker can share dependency registration, settings validation, and telemetry while keeping their own hosts.
---

*By [Leandro Melão Medeiros](https://www.linkedin.com/in/medeirosleandro/), creator and principal architect of Anarchy I/O*

Imagine an Orders API that accepts an order and a worker that picks it up for fulfillment. The API has an HTTP
contract to honor. The worker has to decide when to acknowledge a message and what to do when delivery is repeated.
On call, I want to follow one order through both processes. At startup, I want both to tell me when their settings
are wrong. My rule is to share how common capabilities are assembled and let each host own how its work runs.
{: .post-lede}

That distinction shaped the [Anarchy I/O Toolkit]({{ '/' | absolute_url }}), the open-source .NET 10 platform I
built for application composition, infrastructure integrations, and build automation. The Orders API and worker
can use the same repository, settings validation, and telemetry setup. Accepting an order and fulfilling it are
separate workflows with their own failure modes. I'd share a business rule between them when it means the same
thing in both places; each host still decides what work to run and when.

## Share composition at startup

I would put the common registrations in a small set of dependency injection modules. Each entry point applies
them to its own service collection. The API maps HTTP requests to orders in ASP.NET Core; the worker runs its
processing loop on the .NET generic host.

<figure class="post-diagram" markdown="1">

```mermaid
flowchart TD
    accTitle: Two Orders hosts apply the same composition modules
    accDescr: The ASP.NET Core API and the generic-host worker each register shared services, settings validation, and telemetry in their own container.
    API["Orders API<br/>ASP.NET Core"] --> Shared["Shared modules<br/>Services, settings, telemetry"]
    Worker["Orders worker<br/>.NET generic host"] --> Shared
```

<figcaption>Each process composes its own dependencies at startup. The arrows show reuse of registration code.</figcaption>
</figure>

- **Services.** Both hosts call `UseModule` with the same Orders repository module. Each host supplies its own
  connection options, so the module can work without knowing what either host calls its configuration section.
  The [module decision]({{ '/decisions/0003-dependency-injection-modules.html' | absolute_url }}) shows how to pass
  those options in.
- **Settings.** Validate settings at startup so a bad value fails before the first order. A scaffolded monorepo
  [shares one settings type by default]({{ '/decisions/0004-validated-app-settings.html' | absolute_url }}). If only
  the API needs an authentication authority and only the worker needs a queue URL, I'd give them separate settings
  types that both reuse the repository options. Neither process should have to supply a dummy value to satisfy the
  other's validation.
- **Telemetry.** `AppTelemetry` gives both processes the same logging and metric conventions. I'd share the
  provider and exporter setup, then give each process a distinct service name so I can tell who emitted a log.
  The [observability guide]({{ '/guides/observability.html#sending-telemetry-to-a-backend' | absolute_url }}) shows
  how to connect those signals to a backend.

Correlation is where the difference between the hosts matters. On the API, `UseCorrelationId()` opens a scope
for the HTTP request. If I publish to SQS, I opt into forwarding the IDs as message attributes. In the worker,
the handler opens its own scope from the mapped message with `BeginCorrelationScope(logger)`. The same
correlation ID can appear in both logs even though the worker never sees an `HttpContext`. The
[correlation guide]({{ '/guides/observability.html#correlation-ids' | absolute_url }}) shows how to wire both ends.

## Use the modules, write your own, or skip them

A module makes decisions for you, including how long each service lives. The toolkit's SQS module, for example,
registers the AWS client as scoped, so each scope gets its own. Your team may prefer one shared client, or have
registration rules it can't change. That's why the modules are opt-in, and why there are three ways to register the
same publisher:

```csharp
// 1. Keep the toolkit's module, but register the client first with the lifetime you want.
services.AddSingleton<IAmazonSQS>(_ => new AmazonSQSClient());
services.UseModule(new ModuleSqsMessageBroker(ReadSqsOptions), configuration, environment);

// 2. Apply a module you wrote, with the services and lifetimes you chose.
services.UseModule(new ModuleOrdersMessaging(), configuration, environment);

// 3. Leave modules out and work with IServiceCollection.
services.AddSqsMessageBroker(ReadSqsOptions(configuration));
```

- **Change one registration.** Most toolkit registrations only fill in what's missing, so a service you register
  first is kept. The [dependency injection guide]({{ '/conventions/dependency-injection.html#overriding-a-toolkit-registration' | absolute_url }})
  lists the exceptions and shows how to replace a service afterwards.
- **Write your own module.** `IDependencyInjectionModule` has one method, `RegisterServices`. Yours can call the
  toolkit's extensions, register the toolkit's types with different lifetimes, or use none of them.
- **Stay with plain .NET.** Toolkit modules wrap `Add*` extensions or ordinary registrations. You can call those
  extensions, or register the types yourself with `AddScoped` and `AddSingleton`, and never call `UseModule`.

If you change a lifetime, check what consumes the service: a singleton shouldn't hold on to something scoped.
Scaffolded applications do start with the toolkit's modules wired in, but that wiring is in a startup class you own.
Its comments list the registrations to keep if you replace the default module.

## Put dependencies where they belong

I use layers to answer a project-reference question: what can depend on what? In an adopter solution, references
can point to the same layer or inward. The [architecture guide]({{ '/guides/architecture.html#the-layers' | absolute_url }})
shows the default layers and the stricter package hierarchy used in the toolkit's own repository.

For Orders, I'd put `IOrderRepository` beside the application logic that needs it, its PostgreSQL implementation
in Infrastructure, and the shared registrations in Bootstrap. The order logic has no reason to import Npgsql or
know how a host starts. That boundary gives me a place to change the database adapter, while leaving SQL, schema
migration, and a new provider's behavior as real work. The same judgment applies to messaging: the toolkit offers
[broker-neutral publishing contracts and separate adapters]({{ '/packages/#infrastructure-adapters-to-external-systems' | absolute_url }}).
The Orders application still owns message destinations and payloads, and the worker decides when to acknowledge
or retry a message.

## Keep the defaults you can explain

`make check_layering` can enforce a dependency rule the team has agreed to. You can adapt the layout or leave the
check out. A predictable place for shared registrations is useful; an extra project with nothing to separate is
ceremony. The layers don't pick an application style for you, either. Whether Orders uses Clean Architecture, vertical
slices, or a plain service class is a decision for the team that owns it. The same judgment applies to startup: if I need a different middleware order, I can compose the
[public startup blocks]({{ '/guides/composing-startup.html' | absolute_url }}) directly or use the extensions I
need in my own startup.

In an existing solution, try [registering `Anarchy.Toolkit.Core.Telemetry`]({{ '/guides/observability.html#start-here' | absolute_url }})
in two processes while keeping their current hosts and build. A scheduled job, CLI command, or Blazor UI changes
how the work starts, but I'd ask the same question of each: can it pick up a shared improvement without inheriting
the last host's assumptions? That's when a common foundation earns its place.
