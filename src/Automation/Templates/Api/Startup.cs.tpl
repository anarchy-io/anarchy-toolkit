using {{ModuleNamespace}};
using {{SettingsNamespace}};
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Composition.Startup;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;{{SwaggerUsings}}

namespace {{Namespace}}.Composition;

public sealed class {{Startup}}(IWebHostEnvironment environment, IConfiguration configuration)
    : RestApiWebAppStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
{
    protected override string ApiName => "{{Title}}";

    protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services) =>
        base.ConfigureWebCustomServices(services)
            .UseModule(new ModuleLibBootstrap<ModuleAppSettings, AppSettings>(), Configuration, Environment)
            .SetupAuthorization(readScope: "{{Scope}}:read", writeScope: "{{Scope}}:write", adminScope: "{{Scope}}:admin"){{Swagger}};
}
