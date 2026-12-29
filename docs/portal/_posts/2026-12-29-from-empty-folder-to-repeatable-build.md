---
title: "From an Empty Folder to a Repeatable .NET Build"
author: "Leandro Melão Medeiros"
series: "Building Anarchy"
chapter: 3
excerpt: >-
  Shop's Catalog API and stock-sync worker build on my laptop. Can a teammate run the same checks from a fresh clone?
  That's the build I wanted Anarchy to give me.
---

*By [Leandro Melão Medeiros](https://www.linkedin.com/in/medeirosleandro/), creator and principal architect of Anarchy I/O*

Say I'm adding a stock-sync worker to Shop, a solution that already has a Catalog API. I run the unit tests from
my editor and open a pull request. CI fails in a suite I didn't run. A teammate trying to reproduce the failure
finds a test command in the README and a different one in the pipeline. Both were right at some point.
{: .post-lede}

That's the gap I wanted the build ecosystem in the **Anarchy I/O Toolkit**, an open-source developer platform for
.NET, to close. Even with shared libraries, a developer can still be left guessing which SDK to use, which projects
count as integration tests, or where to put the code both applications need. Copying a build script and a README
only gives those answers a new place to drift. I wanted the starting layout, the commands people read about, and
the checks they actually run to agree.

## The solution comes first

I made **bootstrap** and **scaffold** two built-in commands of the same `anarchy-toolkit` CLI because they solve
different problems. Bootstrap creates a whole layered .NET solution and its build setup in a new or empty
directory. Scaffold adds a project to a solution that already exists. The new project is ordinary, editable .NET
source. It joins the solution and uses its package management; I can change the entry point or the implementation
as the application develops.

Here's how I'd start Shop from scratch. This example uses the .NET 10 SDK and access to NuGet.org, with GNU Make
and Bash for the two `make` commands:

```bash
dotnet tool install --global Anarchy.Toolkit.Automation.Build.Cli
anarchy-toolkit bootstrap Shop --output ./Shop --layout monorepo
cd Shop
anarchy-toolkit scaffold api Catalog
anarchy-toolkit scaffold job StockSync
make install
make pull_request
```

**On Windows:** Use WSL to run the Make commands as written. In native PowerShell, set up the SDK and development
environment yourself in place of `make install`, then run `./scripts/build.anarchy.ps1 PullRequest`. The
[Windows build guide]({{ '/guides/automation-builds.html#without-make-including-windows' | absolute_url }}) shows
how to call targets with PowerShell or `dotnet` directly and which wrappers still need Bash.

After `bootstrap` and the two `scaffold` commands, these are the main parts of the generated solution:

```text
Shop/
├── Shop.sln
├── Makefile
├── global.json
├── Directory.Build.props
├── Directory.Packages.props
├── .fallout/
│   └── parameters.json
├── build/
│   ├── _build.csproj
│   └── Build.cs
├── scripts/
│   ├── build.anarchy.sh
│   └── build.anarchy.ps1
├── src/
│   ├── Library/
│   │   ├── Core/Core.csproj
│   │   ├── Infrastructure/Infrastructure.csproj
│   │   ├── Bootstrap/Bootstrap.csproj
│   │   └── Runtime/Runtime.csproj
│   └── Apps/
│       ├── Apis/Catalog/
│       │   ├── Catalog.csproj
│       │   └── EntryPoint.cs
│       └── Jobs/StockSync/
│           ├── StockSync.csproj
│           └── EntryPoint.cs
└── tests/
    ├── Common/Common.csproj
    ├── Unit/Unit.csproj
    ├── Integration/Integration.csproj
    └── EndToEnd/EndToEnd.csproj
```

Bootstrap creates the shared libraries and the build host. By default it also creates the three test projects and
their shared `Common` project; `--no-tests` skips them. The two scaffold commands add separate entry points, with
`StockSync` starting as a long-running worker. Deciding how to reconcile stock counts is still my work. The mock
server and agent skills are opt-in. The
[CLI reference]({{ '/getting-started/cli-tool.html' | absolute_url }}) and
[first-solution guide]({{ '/guides/greenfield-solution.html' | absolute_url }}) cover the other choices.

## Give the architecture a check it can fail

If Shop needs one rule for which items count as in stock, I'd put it in `Core`, where either host can use it. The
database adapter belongs in `Infrastructure`, `Bootstrap` wires the dependencies, and `Runtime` provides shared
hosting code. The API and worker sit in `Apps`, each with its own entry point. The direction matters: a project may
reference its own layer or a lower one. If `Core` takes a reference to `Infrastructure`, `make check_layering`
rejects it. A reviewer can spend the discussion on what the stock rule should do.

I find it helpful to draw a line between what the build can see and what a teammate needs to read. A project
reference is visible to the build. The reason we keep the stock rule out of either host belongs in the project's
documentation. The libraries, test projects, and build host each start with a README that says what they're for. For a convention we
change, I want a short decision record that explains why. The next developer needs both the rule and its purpose.

## Run the pull request before opening it

`make install` sets up the local development environment, restores packages, and compiles. After that,
`make pull_request` is the command I want a teammate to know. Make is the entry point: it launches the .NET build
host (`build/_build.csproj`) with the `PullRequest` target. Shop selects its build components in `build/Build.cs`,
and the shared logic comes from the `Anarchy.Toolkit.Automation.Build` NuGet package pinned in
`Directory.Packages.props`.

`PullRequest` runs lint, checks layering when that component is enabled, and runs the unit, integration, and
end-to-end suites it finds. The starter has a generated integration test for the API; the empty test suites are
skipped until I add tests. I wire CI to call that same build target.

If the tests need a database or a broker, `PullRequest` can optionally handle the Docker containers too. I describe
them in `docker/docker-compose.yml` and swap `IDockerBuild` for `ITestEnvironmentBuild` in `build/Build.cs`. The build
then starts them and [waits for the ones I name]({{ '/packages/Automation.Build/#prepare-local-services-for-tests' | absolute_url }})
before the integration and end-to-end suites. For the HTTP services Shop calls, the optional
[mock server]({{ '/guides/mock-server.html' | absolute_url }}) answers with responses kept in the repository, both in
tests and while I develop. A new teammate then has fewer secrets to set up: a mocked supplier API doesn't need a real
API key. Anything I don't mock still needs its own credentials.

That gives me a useful definition of repeatable: from a clean checkout, with the required SDK, package feeds,
and test dependencies available, a teammate can ask the build to do what CI does. The same command won't guess at a
missing database or credential. I still have to make those inputs explicit, whether that's a Compose file, a mock,
or a secret that a test really needs. But if CI finds a failing catalog test, the first answer can be a command in
the repository instead of a tour through pipeline YAML.

I keep validation separate from delivery, too. The
[build components]({{ '/guides/automation-builds.html' | absolute_url }}) can prepare NuGet versions and release
notes, pack libraries and publish them in dependency order, or build and push container images when configured.
The team still owns deploying the Catalog API and running the worker in the right environment. A published image
gives that pipeline something to deploy; the team decides how to roll it out.

## Start where the friction is

If Shop is already in production, I'd [add the build alongside the existing one]({{ '/guides/adopting-existing-solution.html' | absolute_url }}).
Keep the targets CI already calls. Point the new build at the source and test folders you have, and compare what
both builds actually run before changing the gate. If the build already serves the team well and the worker only
needs shared telemetry, take an [individual package]({{ '/getting-started/consuming-packages.html' | absolute_url }})
and keep the rest of the workflow.

Whether I start in an empty folder or an old repository, I use the same test: when the next developer adds a job,
can they tell where its code goes and reproduce a failed check from a fresh clone? That's when the build starts
saving time for someone other than the person who wrote it.
