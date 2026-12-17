# 0011. Anarchy build automation, without deployment components

## Context

Every repository re-implemented compile, lint, test, pack and run targets, with small differences that made switching between repositories slow. The build started as components that also carried AWS deployment flows (Lambda, [CodeDeploy](https://aws.amazon.com/codedeploy/), KMS, Slack) that were company-specific.

## Decision

Build automation ships as `Anarchy.Toolkit.Automation.Build`: reusable Anarchy components (`IStandardBuild`, `ILayeringBuild`, `IMockServerBuild`, `IDockerBuild`, ...) composed in `build/Build.cs`, with a distributed Makefile and scripts as the developer entry point. Deployment components are left out: packages and container images are built and published; deploying them is left to each organization.

## Consequences

- `make compile`, `make test_unit`, `make pull_request` mean the same in every solution.
- Parameters (`.fallout/parameters.json`) and overridable members adapt targets without forking them.
- Teams that deploy with CodeDeploy or Lambda zips keep a separate release build, next to the toolkit's build.

## Alternatives considered

- **Keep the previous build tooling.** Rejected: it was discontinued, and the toolkit's components need an actively maintained engine.
- **Keep deployment components.** Rejected by the [Vendor-neutral value](README.md#values).
