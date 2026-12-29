---
title: "Company Standards You Can Upgrade"
author: "Leandro Melão Medeiros"
series: "Building Anarchy"
chapter: 4
excerpt: >-
  A company preset wires shared engineering into the next .NET service. The code it selects can evolve on its own release schedule.
---

*By [Leandro Melão Medeiros](https://www.linkedin.com/in/medeirosleandro/), creator and principal architect of Anarchy I/O*

At Acme, the Orders API logs that it accepted a request. A worker in the separately maintained Inventory service
logs that it couldn't reserve stock. The person on call has both logs open and still can't tell whether they're
looking at the same request. Each team copied its telemetry setup from a different example. Both thought they
were following the company standard.
{: .post-lede}

In [chapter 2]({{ '/blog/sharing-a-foundation-across-dotnet-apps/' | absolute_url }}), the Orders API and its worker
shared composition within one solution. Across independent services I'd ask a different question: can Acme's
platform team release a fix once, get it into the next service by default, and let each existing team decide when
to take it? That takes a versioned implementation and a way to wire it into each new solution.

## Who owns the standard?

The **Anarchy I/O Toolkit** is an open-source .NET developer platform. Its CLI can generate a solution and its
build setup. A [preset]({{ '/guides/automation-preferences.html#presets' | absolute_url }}) is a versioned recipe
in `anarchy-preset.json` that tells the CLI which company defaults and dependencies to use. The preset can wire
in Acme's telemetry package; the package is where the implementation lives.

<figure class="post-diagram" markdown="1">

```mermaid
flowchart TD
    accTitle: Who owns Acme's shared telemetry standard
    accDescr: Anarchy provides telemetry and composition mechanisms. Acme's platform team owns the contract and releases a telemetry package. Acme's preset selects and wires that package into new solutions. Application teams own their services and decide when to upgrade.
    Toolkit["Anarchy Toolkit<br/>Telemetry and composition"] -->|supplies building blocks| Platform["Acme platform team<br/>Owns the contract and package"]
    Platform -->|publishes| Preset["Acme preset<br/>Selects and wires the package"]
    Preset -->|sets defaults for new solutions| Teams["Orders and Inventory teams<br/>Own their services and upgrades"]
```

<figcaption>Acme's platform team can release a shared fix without owning the Orders or Inventory repositories.</figcaption>
</figure>

Anarchy supplies the telemetry and correlation mechanisms. Acme's platform team owns the `X-Request-Id` convention
and implements it in `Acme.Toolkit.Telemetry`, together with the logging setup and opt-in message propagation.
The preset maps `Acme.*` to the private NuGet feed, selects the package version, and applies the company module
before the toolkit's defaults. Feed credentials stay with NuGet; services supply the collector endpoint and any
telemetry credentials at runtime.

The Orders team decides what to log when it rejects an order. The Inventory team owns retries and opens a
[correlation scope]({{ '/guides/observability.html#correlation-ids' | absolute_url }}) using Acme's options around
its message handler. I'd send one request and look for the same ID in both logs. That tells me the two teams can
follow a request across services when they're on call.

## Compose the standards you need

I'd put the company-wide namespace and telemetry defaults in Acme's engineering preset and keep AWS-specific
choices in a second preset. A team hosting elsewhere can use the engineering preset on its own. For a new Orders
solution that will host Lambda applications, I'd start with both approved releases by repeating `--preset`:

```bash
anarchy-toolkit bootstrap Orders --output ./Orders \
  --preset Acme.Engineering.Preset@2.1.0 \
  --preset Acme.Aws.Preset@1.3.0
```

The CLI reads preset packages from the local NuGet cache;
[restore the versions first]({{ '/guides/automation-preferences.html#install-a-preset-package' | absolute_url }}).
Without `@version`, it picks the highest installed version, which can differ between machines. A local preset
folder also works; use a known revision, since a saved path and the manifest's version don't pin its contents.

Later presets win for the same preference key, replacing lists as a whole. Module and host-builder statements
are emitted in preset order, so I'd give one preset ownership of telemetry registration. The
[company stack guide]({{ '/guides/bringing-your-company-stack.html' | absolute_url }}) covers host configuration and
build policy; the [preset reference]({{ '/guides/automation-preferences.html#presets' | absolute_url }}) includes
optional agent skills.

## How the standard changes over time

Bootstrap saves the preset references and preferences in `.anarchy-toolkit.json`, with local paths relative to
the solution. When you scaffold another application there, the CLI uses the saved preferences and reads the
saved presets for packages, module wiring, and host-builder statements. If the solution has a shared composition
module, the new application calls the existing module. A separate layout or namespace flag applies to that run
unless saved with `--save-preferences`. See the [preferences guide]({{ '/guides/automation-preferences.html#resolution-and-defaults' | absolute_url }})
for which values the CLI and the build use.

Say Acme fixes a missing log-scope option in `Acme.Toolkit.Telemetry` 1.4.1. Where the fix goes depends on what
each team needs:

- **Existing services:** Orders and Inventory can each update their NuGet dependency to 1.4.1 on their own
  schedule. If the Inventory handler never opened the message scope, its team still needs to change the handler.
- **New solutions and future scaffolds:** Acme can release a preset that selects 1.4.1 for new solutions. Changing
  a saved preset reference changes which recipe later scaffolds read. It doesn't reapply the preset's preferences,
  change an existing package pin, or regenerate entry points, the build host, or copied skills.
- **Toolkit files and dependencies:** `anarchy-toolkit upgrade` can update selected `Anarchy.Toolkit.*` packages
  and offers the same sync as `make boilerplate_sync`. Sync updates toolkit-managed blocks and can add missing
  toolkit files. It honors `boilerplate.preserve` and protects replacements declared by saved presets it can resolve.

I'd start with one convention two services already need. Try a
[local preset folder]({{ '/guides/automation-preferences.html#presets' | absolute_url }}) in a new solution, then
see what an existing service has to change to adopt the shared package. That's the starting point for a hands-on
follow-up, *Shipping your own Presets*: move that recipe from a folder into a versioned package and see what the
next team actually has to do to use it.
