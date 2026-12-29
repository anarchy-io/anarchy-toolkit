---
title: "Why I Built Anarchy"
author: "Leandro Melão Medeiros"
series: "Building Anarchy"
chapter: 1
excerpt: >-
  Copying a service gets you to the first commit. What happens when five copies need the same fix? That question
  shaped the Anarchy I/O Toolkit.
---

*By [Leandro Melão Medeiros](https://www.linkedin.com/in/medeirosleandro/), creator and principal architect of Anarchy I/O*

A team needs an Orders API. The fastest way to get it running is to copy a service that already works, delete the
business logic, and keep the startup code, logging, and build. By the time the first endpoint is ready, the team
has saved real work. It also has a new copy of everything it kept.
{: .post-lede}

I've spent 16 years as a software engineer, and I've seen versions of that decision play out again and again.
Copying worked well enough to become a habit. I started paying attention to what happened six months later.

I'd tried to solve parts of this before, in smaller projects in Delphi, PHP, and TypeScript. On a delivery team,
time spent making code reusable is time you could spend shipping something stakeholders can use. Sometimes that
investment pays off; sometimes the deadline or the risk of building an abstraction too early makes the smaller fix
the right call. I built Anarchy independently to see how far I could take those ideas without weighing every
improvement against the next feature a product needed.

## The problems that kept coming back

1. **A fix stayed where it was made.** One team would diagnose a startup failure and fix it. Another would hit the
   same failure months later, in code that still looked familiar, and start from scratch. By the next .NET LTS
   upgrade, a single line on the roadmap could mean a separate investigation in every repository.
2. **The template started making architecture decisions.** When it came time to add a worker to process those
   orders, the API was the example close at hand. The worker needed the same configuration and telemetry, but those
   pieces were tangled up with the web host's assumptions. A choice that made sense for one application had become
   the default for another without anyone deciding it should.
3. **Every repository came with a build to learn.** Open a neighboring service and familiar commands could pick up
   different tests or validate different things. To find out what CI would actually run, you had to read the pipeline
   and follow it into that repository's scripts. The basics of building and checking a .NET solution had become
   local knowledge.
{: .post-problems}

<figure class="post-diagram" markdown="1">

```mermaid
flowchart TD
    accTitle: How copied code turns into duplicate maintenance
    accDescr: The API and worker keep separate copies of the startup code, so each team investigates and fixes the same problem on its own.
    Startup["Copied startup code"] --> API["Orders API"]
    Startup --> Worker["Orders worker"]
    API --> ApiFix["Local fix"]
    Worker --> WorkerFix["Same fix again"]
```

<figcaption>Copying saves setup time. Every copy still needs someone to maintain it.</figcaption>
</figure>

All three problems grew out of the same good instinct: give teams the freedom to own and ship their services.
The part I wanted to change was how often that freedom came with a separate copy of the work that supported it.

## The project brief: make the next fix reusable

> **Fix the shared part once. Let each team decide when to take the fix.**
{: .post-brief}

That became the **Anarchy I/O Toolkit**, an open-source developer platform for .NET 10. It gives you libraries for
things like configuration, telemetry, and hosting; build tools you can run locally and in CI; and a command-line
tool that gets a solution or an application started. The pieces are designed to work together, and each can be
adopted on its own. The Orders API can take a library and keep its build. The worker can share the same telemetry
setup while keeping its own entry point.

.NET doesn't need another application framework, and I wasn't trying to write one. Hosting, configuration, dependency
injection, and logging already have good foundations in the platform, so the toolkit builds on them. What I wanted to
share was the work teams repeat around those foundations. How the application itself is designed stays with the team
that owns it.

That was my test for the toolkit's defaults, too. I want a convention to solve a problem I can name, and I want
developers to be able to see where to change it. That's the idea behind the name *Anarchy*: give teams a starting
point they can understand, question, and adapt.

## How I built it

The problems gave me three pieces of work. They became the toolkit's three complementary pillars:

1. **Infrastructure — reuse capabilities and integrations.** I put shared pieces such as telemetry, persistence, and
   hosting in independently versioned [NuGet packages]({{ '/packages/' | absolute_url }}). A team can review an
   upgrade and take it when the service is ready. Someone still has to own compatibility, but now there's one place
   to make, test, and explain the fix.
2. **Architecture — define boundaries and decide what to share.** I use
   [layers]({{ '/guides/architecture.html' | absolute_url }}) to keep business logic independent of infrastructure.
   I use [dependency-injection modules]({{ '/guides/composing-startup.html' | absolute_url }}) to group service
   registrations the API and worker both need. Both can call the same module while choosing their own settings,
   hosts, and business logic. The modules are opt-in: a team can write its own or register services directly on
   .NET's `IServiceCollection`.
3. **Build Ecosystem — automate development, validation, and packaging.** With the
   [build components]({{ '/guides/automation-builds.html' | absolute_url }}), developers can run the same checks
   locally and in CI. If a project takes a dependency across a boundary the team agreed on, the build can name
   that reference. Build and packaging can be shared while each team still owns its deployment.

### How a new application actually starts

I wanted the next team to have a place to start other than the Orders API's source tree. That's why
[`anarchy-toolkit`]({{ '/getting-started/cli-tool.html' | absolute_url }}) separates creating a solution from adding
an application:

- **`bootstrap` starts a .NET solution.** In an empty folder, the CLI generates a solution layout, a build project,
  and the scripts to run it. You can start with one application or a solution for several.
- **`scaffold` adds an application to a solution.** Run `anarchy-toolkit scaffold api Orders`, for example, and the
  CLI adds a starter API project with an entry point, a startup class, and a sample endpoint. It can also generate a
  worker, a web UI, or a command-line app. From then on it's ordinary .NET source you can read and change.

A template is useful for the files that ought to belong to the application. The behavior those files share can live
in a library with its own releases. That distinction is what makes the generated code a starting point.

AI-assisted development makes this more relevant. Generating another implementation can be quick; maintaining it
alongside the others still takes work. Project instructions and
[agent skills]({{ '/getting-started/cli-tool.html#agent-skills' | absolute_url }}) can help an agent find libraries
and conventions it might otherwise miss. A shared package gives people and agents the same implementation to use,
and a build check can reject a forbidden dependency regardless of who added it.

## What changes for the next service?

Go back to the Orders API and its worker. Say the identifier that lets you follow an order through both sets of
logs, its correlation ID, gets lost during the handoff. If the company keeps its
[telemetry setup]({{ '/guides/bringing-your-company-stack.html' | absolute_url }}) in a shared package, that fix can
ship in a package release. Existing services can upgrade and verify their logs on their own schedules.

To give new services the fixed version from day one, the company can update its **preset**: a recipe the CLI can
use to add the company's own packages, defaults, and setup code as it generates projects. The published package
carries the fix; the [preset]({{ '/guides/automation-preferences.html#presets' | absolute_url }}) tells the CLI how
to wire it into a new service. The next team gets the improvement even if they never hear the story of the Orders API.

<figure class="post-diagram" markdown="1">

```mermaid
flowchart TD
    accTitle: How a shared fix reaches existing and new services
    accDescr: A fix ships in a new package version. Existing services can upgrade independently. An updated company preset uses that version in new services.
    Fix["Fix the shared module"] --> Release["Release a new version"]
    Release --> Existing["Existing services<br/>opt in"]
    Release --> Preset["Update the preset"]
    Preset --> Next["New services<br/>get the fix"]
```

<figcaption>One release gives existing teams an upgrade path and the next project a better starting point.</figcaption>
</figure>

## How I want Anarchy to grow

The real test is how Anarchy behaves in a codebase I didn't design. If a team has to reorganize a working
application to use one telemetry package, I want to know what made that necessary. I publish
the [source](https://github.com/anarchy-io/anarchy-toolkit) and [design decisions]({{ '/decisions/' | absolute_url }})
so other developers can see where those choices came from and judge whether they fit their projects.

I want to make the pieces easier to adopt, combine, and upgrade. For a requirement specific to one company, giving
that team a documented place to plug in its own implementation helps keep the toolkit useful across projects.

## Why Anarchy?

The name wasn't chosen to provoke, although I understand why it might. In popular culture, anarchy is often associated with chaos, riots, lawlessness, and the absence of any meaningful structure. Its philosophical roots, however, describe something considerably different: a society organized through voluntary cooperation, mutual responsibility, and individual autonomy rather than imposed authority and centralized control.

The underlying idea is that people are capable of organizing themselves, establishing agreements, and working together towards common interests without requiring someone to dictate every aspect of their lives. Institutions, where they exist, should enable that cooperation by providing the necessary tools and shared foundations, rather than attempting to control every interaction or prescribe every decision.

Whether such a society could work at scale in the real world is a much broader debate. But as an engineering philosophy, I find the analogy compelling.

Anarchy Toolkit follows a similar principle. It provides developers with shared foundations, infrastructure, conventions, and tools that make it easier to build and maintain software together. It establishes useful boundaries and provides mechanisms for consistency, but deliberately avoids dictating how every application must be structured or how every problem must be solved.

The toolkit should empower developers, not govern them. Teams should be free to adopt what makes sense, extend what is missing, replace what doesn't fit, and organize their applications according to their own needs. The platform provides the means for cooperation without demanding uniformity.

In that sense, **Anarchy <u>isn't about removing structure</u>. It is about creating the conditions in which <u>structure can emerge through collaboration</u> rather than being imposed through control.**

> The goal is not to make every application look the same. It is to make it easier for developers to build better software together, on foundations they can trust and evolve themselves.
{: .post-brief}

## Try it on a real piece of work

- **In an existing solution**, pick a problem you've solved in more than one place. Try an
  [individual package]({{ '/getting-started/consuming-packages.html' | absolute_url }}) for a runtime concern or add
  [build automation]({{ '/getting-started/automation.html' | absolute_url }}) alongside your pipeline, following the
  [existing-solution guide]({{ '/guides/adopting-existing-solution.html' | absolute_url }}).
- **On your next project**, follow the [first-solution guide]({{ '/guides/greenfield-solution.html' | absolute_url }})
  to generate a small solution, run its tests, and see how well the defaults fit the way your team works.
{: .post-next-steps role="list"}

The next time a fix needs to reach a second service, ask what that team has to do to take it. That's how I'd
judge whether Anarchy is earning its place.

This is the first chapter of [*Building Anarchy*]({{ '/blog/building-anarchy/' | absolute_url }}), a series on the
application boundaries, repeatable builds, and company standards behind the toolkit.
