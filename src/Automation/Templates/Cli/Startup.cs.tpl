using {{Namespace}}.Presentation.Command;
using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Runtime.Cli.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Cli.Service;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace {{Namespace}}.Composition;

/// <summary>Composes the command-line application: its name in the usage, its commands and their dependencies.</summary>
/// <remarks>
/// Register each command with AddCliCommand. Apply Toolkit modules here (for example with UseModule) when the commands
/// need settings, telemetry or other Toolkit services.
/// </remarks>
public sealed class {{Startup}} : IDependencyInjectionModule
{
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment) =>
        services
            .AddCli(new CliApplicationOptions("{{CommandName}}"))
            .AddCliCommand<HelloCommand>();
}
