## Toolkit composition

The generated `Startup` is an `IDependencyInjectionModule` that `CliEntryPoint` applies before running a command: it
names the application with `AddCli` and registers each command with `AddCliCommand`. It registers no settings or
telemetry; apply the Toolkit modules your commands need (for example with `UseModule`) in the same method.

