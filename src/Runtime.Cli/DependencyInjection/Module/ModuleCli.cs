using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Runtime.Cli.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Cli.Service;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Cli.DependencyInjection.Module;

/// <summary>
/// Registers the command-line application through <c>AddCli</c>: the <see cref="CliApplication"/>, its options, the
/// console and the Spectre.Console prompter.
/// </summary>
/// <param name="options">Reads how the application presents itself from the configuration.</param>
public sealed class ModuleCli(Func<IConfiguration, CliApplicationOptions> options) : IDependencyInjectionModule
{
    /// <summary>Uses fixed options.</summary>
    /// <param name="options">How the application presents itself.</param>
    public ModuleCli(CliApplicationOptions options) : this(_ => options)
    {
    }

    /// <inheritdoc/>
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment) =>
        services.AddCli(options(configuration));
}
