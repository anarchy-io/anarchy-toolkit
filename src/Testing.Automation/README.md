# Anarchy.Toolkit.Testing.Automation

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/) · **Pillar:** Build Ecosystem · **Layer:** Testing · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

A reusable verification run for [presets](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-preferences/#presets): it proves that a solution bootstrapped with your preset builds, passes the layering check and answers health on every host, with no edits. Install it in a test project, not a shipped application project.

```bash
dotnet add <TestProject>.csproj package Anarchy.Toolkit.Testing.Automation
```

## Preset verification

`PresetVerificationRun.RunAsync(options)` runs fixed steps in a temporary folder (or `Root`):

1. `anarchy-toolkit bootstrap <SolutionName> --output <root> --no-tests --preset <Preset>` plus `BootstrapArguments`;
2. scaffolds a container API (`Orders`), a Lambda API (`Payments`) and a container job (`Reports`), each with `ScaffoldArguments`;
3. runs the solution's `CheckLayering` target;
4. builds every host in Release with warnings as errors, plus a local runner that invokes the Lambda entry point in process;
5. starts a fake Systems Manager endpoint (`AWS_ENDPOINT_URL_SSM`) that records the requested Parameter Store paths, and reads each host's `/health/instance`.

Every host must answer `status: healthy`, and the recorded paths must equal `ExpectedParameterStorePaths` (order and repeats ignored). Anything else your preset adds is checked in `VerifyHost`, which receives the host kind and its health JSON. A failure throws `PresetVerificationException` with the failing command's output.

```csharp
using Anarchy.Toolkit.Testing.Automation;

[Fact]
public async Task Preset_PassesVerification()
{
    await PresetVerificationRun.RunAsync(new PresetVerificationOptions
    {
        Preset = "Acme.Preset@1.2.0", // or a folder containing anarchy-preset.json
        Environment = new Dictionary<string, string> { ["DOTNET_ENVIRONMENT"] = "Testing", ["ACME_STAGE"] = "acceptance" },
        ExpectedParameterStorePaths = ["/acme/acceptance/orders", "/acme/shared"],
        VerifyHost = (kind, health) => health.GetProperty("writer").GetString().Should().Be("AcmeHealthWriter", kind.ToString())
    }, TestContext.Current.CancellationToken);
}
```

The run adds test AWS credentials and region when `Environment` has none, and `PORT` for the container API and the job. It creates `Root` when the folder does not exist. `AdditionalHealthPaths` lists more health paths probed on every host; each body is passed to `VerifyHost`. Local environments read no Parameter Store: the fake endpoint answers every request. The preset package must be restorable into the global packages folder (see [Install a preset package](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-preferences/#install-a-preset-package)).

### Hooks and customisation

- `Cli` runs the CLI; by default the installed `anarchy-toolkit` tool. `ToolkitCli.Process("dotnet", "anarchy-toolkit")` runs a local tool, or pass any `ToolkitCliCommand` delegate.
- `AfterScaffold` runs before `CheckLayering` and `BeforeBuild` after it; both receive a `PresetVerificationContext` (solution root, build project, host projects, Lambda runner project), for example to point package references at local sources.
- `LambdaRunnerTestKitReference` is the MSBuild item that brings `Anarchy.Toolkit.Testing.Runtime.Web.Aws` into the runner (by default a package reference without a version: the runner inherits the solution's central package management, so list `Anarchy.Toolkit.Testing.Runtime.Web.Aws` in `Directory.Packages.props`).
- `LambdaRunnerTestKitReference` also accepts a full item, including a `VersionOverride`, when the test kit is pinned (for example `<PackageReference Include="Anarchy.Toolkit.Testing.Runtime.Web.Aws" VersionOverride="10.0.0" />`).
- `BuildLock` serializes builds when several runs share project outputs. Host names, the health path and timeout are configurable.

The former `PresetAcceptance*` and `AcceptanceHostKind` names remain as `[Obsolete]` wrappers that forward to the `PresetVerification*` and `PresetHostKind` types.

## Helpers

`FakeParameterStore`, `FreePorts`, `HealthProbe`, `LambdaRunner` and `ProcessRunner` are public for scenarios the fixed run does not cover.

## Dependency boundaries

The package references no Toolkit package and no provider SDK: it drives the CLI, `dotnet` and the generated hosts as processes. It needs the .NET SDK on the path and, by default, the installed `anarchy-toolkit` tool.

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
