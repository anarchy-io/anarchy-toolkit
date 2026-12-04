# Anarchy.Toolkit.Runtime.Cli

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Runtime · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Console-application hosting: commands composed through dependency injection, dispatched with `--help` and exit codes, and Spectre.Console wizard prompts.

```bash
dotnet add package Anarchy.Toolkit.Runtime.Cli
```

- `CliEntryPoint.RunAsync<TStartup>(args)` reads the optional `appsettings.json` files and environment variables, applies the startup `IDependencyInjectionModule`, runs the command named by the first argument and returns its exit code. Ctrl+C cancels the command's token.
- Implement `ICliCommand` (`Name`, `Usage`, `Description`, `RunAsync`) and register it with `AddCliCommand<TCommand>()`; `AddCli(new CliApplicationOptions("my-tool"))` or `ModuleCli` names the application in the usage.
- No arguments, `--help`, `-h` or `help` show every command; `<command> --help` shows one. Exit codes (`CliExitCode`): `0` success, `1` failure or unexpected exception (reported, not thrown), `2` unknown command, `130` interrupted.
- `IWizardPrompter` abstracts the console (`Ask`, `Confirm`, `SelectOne`, `SelectMany`, `RunWithProgress`, `ShowNextSteps`, `ShowUsage`, `Info`, `Error`); `SpectreWizardPrompter` is the default, escapes user text and falls back to plain lines when output is not interactive. Derive from it for application-specific output.

## When to use it

Choose this package for a command-line executable: an internal tool, an operations script or a guided wizard. Use `Runtime` for jobs and workers, and `Runtime.Web` for APIs.

## How to use it

```csharp
return await CliEntryPoint.RunAsync<Startup>(args);

public sealed class Startup : IDependencyInjectionModule
{
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment) =>
        services.AddCli(new CliApplicationOptions("my-tool"))
            .AddCliCommand<GreetCommand>();
}

public sealed class GreetCommand(IWizardPrompter prompter) : ICliCommand
{
    public string Name => "greet";
    public string Usage => "greet [<name>]";
    public string Description => "Say hello.";

    public Task<int> RunAsync(CliCommandContext context, CancellationToken cancellationToken)
    {
        var name = context.Arguments.FirstOrDefault()
                   ?? (context.Interactive ? prompter.Ask("Name", "world", _ => null) : "world");
        prompter.Info($"Hello, {name}!");
        return Task.FromResult(CliExitCode.Success);
    }
}
```

Register your own `IWizardPrompter` or `IAnsiConsole` before `AddCli` to replace the defaults (tests substitute a scripted prompter). Commands parse their own arguments from `CliCommandContext.Arguments`.

## Third-party dependencies

This package brings these libraries, which its name does not announce:

| Library | Why | In the public API? |
|---|---|---|
| [Spectre.Console](https://www.nuget.org/packages/Spectre.Console) | Prompts, selection lists, spinners and panels of `SpectreWizardPrompter` | Yes (`IAnsiConsole`) |
| [Microsoft.Extensions.Hosting](https://www.nuget.org/packages/Microsoft.Extensions.Hosting) | Configuration and the host environment passed to the startup module | Yes (`IConfiguration`, `IHostEnvironment`) |

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
