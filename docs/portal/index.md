---
layout: home
title: "Anarchy I/O Toolkit"
permalink: /
image: /assets/images/splash/home.png
actions:
  - label: "Get started"
    url: "/getting-started/"
  - label: "Browse packages"
    url: "/packages/"
excerpt: >
  **A .NET developer platform.** An integrated ecosystem for building maintainable .NET applications
  through consistent architecture, reusable infrastructure and automated development workflows. Build without limits.
pillars:
  - image: /assets/images/features/pillars-architecture.png
    alt: "Layered architecture illustration"
    title: "Architecture"
    text: "Layered application structure where dependencies only point down, DI-module composition and enforceable conventions for async, exceptions, enums, endpoints and tests."
    url: "/guides/architecture.html"
    label: "Explore the architecture"
  - image: /assets/images/features/pillars-infra.png
    alt: "Reusable infrastructure components illustration"
    title: "Infrastructure"
    text: "Independently published packages for persistence, messaging, telemetry, configuration, hosting, APIs, UIs and testing: reference only what you use."
    url: "/packages/"
    label: "Browse the packages"
  - image: /assets/images/features/pillars-build.png
    alt: "Build automation pipeline illustration"
    title: "Build Ecosystem"
    text: "Anarchy automation components and the `anarchy-toolkit` CLI: scaffolding, validation, tests, layering checks, packaging, versioning and releases."
    url: "/guides/automation-builds.html"
    label: "Automate the build"
entry_points:
  - image: /assets/images/features/cli-tool.png
    alt: "Terminal window running a scaffolding command, flat outline illustration, red-orange accent on dark background"
    title: "Start with the CLI tool"
    text: "Bootstrap a layered solution with its build, Makefile and scripts, then scaffold APIs, jobs and UIs into it."
    url: "/getting-started/cli-tool.html"
    label: "Bootstrap a solution"
  - image: /assets/images/features/fallout.png
    alt: "Build pipeline of connected gears or blocks, flat outline illustration, red-orange accent on dark background"
    title: "Bring Anarchy automation"
    text: "Add compile, lint, test, layering, packaging and release targets to an existing repository."
    url: "/getting-started/automation.html"
    label: "Add the build"
  - image: /assets/images/features/packages.png
    alt: "Stacked modular building blocks in layers, flat outline illustration, red-orange accent on dark background"
    title: "Pick the packages"
    text: "Persistence, messaging, telemetry, hosting, web and testing kits: reference only what you use."
    url: "/packages/"
    label: "See the catalog"
---

Architecture. Infrastructure. Build engineering. Three pillars, each adoptable on its own, designed to work consistently together.
{: .home-intro}

{% include features.html items=page.pillars %}

## Choose your entry point
{: .home-heading}

Adopt the whole platform, or start with the single piece you need.
{: .home-lead}

{% include features.html items=page.entry_points %}

## Where to go next

- **[Overview](overview/)**: what the platform is, how its three pillars fit together and the ideas behind it.
- **[Getting Started](getting-started/)**: choose between the CLI tool, Anarchy automation and individual packages.
- **[NuGet.org](https://www.nuget.org/profiles/anarchy-io)**: every published `Anarchy.Toolkit.*` package and its versions.
- **[Adoption Advisor](getting-started/advisor.html)**: a few questions about your project, a suggested adoption plan.
- **[Guides](guides/)**: how the platform fits together, walkthroughs for new and existing solutions, and the platform features.
- **[Conventions](conventions/)**: recommendations for your code, each with a way to opt out.
- **[Samples](samples/)**: runnable applications composed from the platform.
- **[API reference](api/)**: the generated reference for every public type.
- **[Blog](blog/)**: why the toolkit exists and the decisions behind it, starting with the [Building Anarchy](blog/building-anarchy/) series.
