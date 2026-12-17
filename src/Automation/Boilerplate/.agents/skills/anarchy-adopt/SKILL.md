---
name: anarchy-adopt
description: "Plan first-time adoption of Anarchy Toolkit: choose between a new solution, an existing repository, or individual packages; set the order of work; find the detailed recipes for build setup, tests, modules, settings and telemetry."
---

# Adopt Anarchy Toolkit

Help the developer choose one adoption path, agree on the scope and sequence, then work through its recipe. Toolkit
docs: https://anarchy-io.github.io/anarchy-toolkit/.

## When to use

- Bringing a .NET repository onto Anarchy for the first time.
- Creating a new solution or adding individual toolkit packages.
- Choosing packages or planning how to plug in a company's logging, metrics, auth or deployment.

If the repository already has `build/_build.csproj` referencing `Anarchy.Toolkit.Automation.Build`, this is ongoing work,
not adoption: load `anarchy-develop` or `anarchy-maintenance` instead.

## Choose a path

Inspect the repository and optional root `.anarchy-toolkit.json`; do not infer a layering mode. Ask the developer if the
path or desired scope is ambiguous.

| Situation | Path and detailed recipe |
|---|---|
| Empty folder or only README/license/`.git` | [New solution](references/new-solution.md) |
| Existing .NET repository without the Anarchy build host | [Existing repository](references/existing-repository.md) |
| Application needs only one capability, not build tooling | [Individual packages and telemetry](references/packages-and-telemetry.md) |

## Plan in this order

1. Confirm the path, applications/capabilities and desired layering mode with the developer.
2. Read only the matching reference recipe above; load `anarchy-compose` for modules/settings/workers or
   `anarchy-environment` for Docker and the mock server when those topics arise.
3. Keep changes small and preserve existing behavior and pipeline contracts. Never overwrite files, move or rename
   projects, publish, push, or destroy data without the developer's approval.
4. Check the relevant targets with `make help`, use the toolkit CLI/build where available, and report what changed,
   what was skipped and the checks run.

**Context warning:** the adoption recipes and bundled guide references are substantial. Once the adoption plan is
settled, start a fresh session to carry it out; bring only the agreed plan and necessary context into that session.

## Shared rules

- The Toolkit has no deployment, infrastructure-as-code or CDK components: do not scaffold or request them from it;
  they belong in the solution's own files.
- Read and preserve existing work (`git status --short`) before edits. Generators refuse to overwrite; report conflicts
  instead of deleting files to make room.
- Install the agent skills with `anarchy-toolkit skills install` if the developer wants them; do not assume consent.
- Choose one layering mode for the whole solution. Folder mode is the baseline under `src/Library`, with standard
  application folders; prefix mode is explicit. Missing preferences are valid. Explicit arguments win over saved
  preferences, which win over code defaults. The bootstrap wizard asks whether there is one application or several;
  non-interactive setup can pass `--layout monorepo|single-app`, and `--application-folder` names the single app's
  folder. See [Automation Preferences](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-preferences.html)
  for the owner and precedence of `.fallout/parameters.json`, `.anarchy-toolkit.json` and one-run arguments.
- Generated namespaces are the root namespace plus the folder path under `src` (the `Library` segment included, e.g.
  `Acme.Shop.Library.Core`, `Acme.Shop.Apps.Apis.Orders`). The root is the solution name unless
  `--root-namespace`/`scaffolding.rootNamespace` says otherwise; `--namespace-prefix`/`scaffolding.namespacePrefix`
  puts a prefix before it. They complement each other and are never de-duplicated: prefix `Acme` with root
  `Acme.Orders` yields `Acme.Acme.Orders`, so do not repeat the prefix in the root.
- Choose test kits by both adopter convenience and transitive dependency cost. `Testing.Core` groups provider-neutral
  resources for related Core contracts; install provider-specific kits such as `Testing.Db.*`, `Testing.Aws` or
  `Testing.Kafka` only when those technologies are used in tests. Reference kits from test projects, not shipped apps.
  See the [package and telemetry recipe](references/packages-and-telemetry.md) and [Testing convention](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html).
- A company layer plugs in without forking: environment names through `AppEnvironments.Configure` in the entry point's
  host-builder hook, services registered before the toolkit modules (they use `TryAdd`), health contract through
  `IHealthResponseWriter`, telemetry through `ICoreTelemetry`/`IMetricRecorder`. See
  [Bringing your company stack](references/guides/bringing-your-company-stack.md). To give every new solution that layer,
  ship it as a preset (`anarchy-preset.json`, selected with `bootstrap --preset`); see the presets section of
  the automation preferences guide. Old package IDs (`Hosting`,
  `Configuration`, `Web`, `Build.*`, ...) are renamed: see the
  [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/#renamed-packages).
- Make and Bash are optional when running supported build targets directly: `./scripts/build.anarchy.ps1 <Target>` on Windows, or `dotnet run --project build/_build.csproj -- <Target> [--parameter value]`. See [Without Make](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-builds.html#without-make-including-windows).

## Install a preset package

When the developer chooses a packaged preset, create `PresetRestore.csproj` in a throwaway directory outside the
solution, substituting the package ID and version:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="Preset.Package" Version="1.0.0" /></ItemGroup>
</Project>
```

Restore against the chosen feed, then bootstrap (replace the feed URL and package ID):

```bash
dotnet restore PresetRestore.csproj --source "<feed-url>"
anarchy-toolkit bootstrap MyApp --output ./MyApp --preset Preset.Package
```

Add further `--source` options if dependencies need other feeds. The CLI reads installed packages, not the feed;
restore and bootstrap must use the same global packages folder (`NUGET_PACKAGES`, else `~/.nuget/packages`). If NuGet
config redirects that folder, set `NUGET_PACKAGES` for both commands. Select an installed version explicitly with
`--preset Preset.Package@1.0.0`, or use `--preset <folder>` for a folder containing `anarchy-preset.json` without a
package restore. Keep feed credentials outside the preset.

## More help

- [Adopting an existing solution](references/guides/adopting-existing-solution.md): change order and constraints.
- [Onboarding recipes](references/guides/onboarding-recipes.md): tests, mocks, settings, modules, health and workers.
- [Pitfalls](references/guides/pitfalls.md): common surprises and fixes.
- [Bringing your company stack](references/guides/bringing-your-company-stack.md): organization-owned integrations.
- [Coming from another build tool](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-builds.html#coming-from-another-build-tool): migration examples and differences.

**Build engine compatibility**: the Anarchy-based build projects run on Fallout, the continuation of NUKE. They are fully
compatible with Fallout targets and components, and mostly compatible with NUKE targets; NUKE is discontinued, so that
gap can widen as Fallout grows. When a repository already has a Fallout build, compose the toolkit's components next to
its targets; when it has a NUKE build, port its targets to Fallout APIs and test each one.
