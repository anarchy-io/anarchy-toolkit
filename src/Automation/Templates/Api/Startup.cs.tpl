using {{ModuleNamespace}};
using {{SettingsNamespace}};
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Composition.Startup;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;{{SwaggerUsings}}

namespace {{Namespace}}.Composition;

/// <summary>Composes the API's Toolkit services and application services.</summary>
/// <remarks>
/// The generated ModuleLibBootstrap registers the validated AppSettings/IAppSettings and Toolkit telemetry as singletons.
/// If you replace that module, keep the registrations your Toolkit services need: AddCoreTelemetry() supplies
/// ICoreTelemetry and AppTelemetry; register IAppSettings as a singleton through ModuleAppSettingsBase or directly.
/// For optional Serilog, add the Toolkit Serilog package and a sink package, import its DI extensions, then uncomment
/// the example below. It adds a logging provider without changing Toolkit instrumentation.
/// </remarks>
public sealed class {{Startup}}(IWebHostEnvironment environment, IConfiguration configuration)
    : RestApiWebAppStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
{
    protected override string ApiName => "{{Title}}";

    protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services) =>
        base.ConfigureWebCustomServices(services)
            // Optional Serilog: add using Anarchy.Toolkit.Infrastructure.Telemetry.Serilog.Extensions.Microsoft.Extensions.DependencyInjection;
            // .AddSerilogTelemetry(logger => logger.WriteTo.Console())
            .UseModule(new ModuleLibBootstrap<ModuleAppSettings, AppSettings>(), Configuration, Environment)
            .SetupAuthorization(readScope: "{{Scope}}:read", writeScope: "{{Scope}}:write", adminScope: "{{Scope}}:admin"){{Swagger}};
}
