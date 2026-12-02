using {{ModuleNamespace}};
using {{Namespace}}.Core.Service;
using {{SettingsNamespace}};
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Host;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace {{Namespace}}.Composition;

public sealed class {{Startup}}(IHostEnvironment environment, IConfiguration configuration)
    : JobStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
{
    protected override IServiceCollection ConfigureJobCustomServices(IServiceCollection services) =>
        services
            .UseModule(new ModuleLibBootstrap<ModuleAppSettings, AppSettings>(), Configuration, Environment)
            .AddScoped<JobService>(){{Worker}};
}
