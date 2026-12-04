## Releases

### 1.0.0

- Add `CliEntryPoint.RunAsync<TStartup>(args)`, `CliApplication`, `ICliCommand`, `CliCommandContext`, `CliExitCode`, `CliUsage`, `AddCli`/`AddCliCommand<TCommand>` and `ModuleCli`: a console application composed from a dependency-injection module, dispatching commands with `--help` and exit codes.
- Add `IWizardPrompter` and `SpectreWizardPrompter`, the generic prompts, selection lists, progress and next-steps output extracted from `Anarchy.Toolkit.Automation.Build.Cli`.
