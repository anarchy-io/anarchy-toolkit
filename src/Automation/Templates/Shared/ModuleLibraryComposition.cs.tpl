using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
{{Usings}}
namespace {{BootstrapNamespace}}.DependencyInjection;

/// <summary>The solution's own modules, applied by every application before the toolkit's modules.</summary>
public sealed class ModuleLibraryComposition : IDependencyInjectionModule
{
    /// <inheritdoc />
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment) =>
        services{{Modules}};
}
