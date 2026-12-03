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

/// <summary>Composes the job's Toolkit services and application services.</summary>
/// <remarks>
/// The generated ModuleLibBootstrap registers the validated AppSettings/IAppSettings and Toolkit telemetry as singletons.
/// If you replace that module, keep the registrations your Toolkit services need: AddCoreTelemetry() supplies
/// ICoreTelemetry and AppTelemetry; register IAppSettings as a singleton through ModuleAppSettingsBase or directly.
/// For optional Serilog, add the Toolkit Serilog package and a sink package, import its DI extensions, then uncomment
/// the example below. It adds a logging provider without changing Toolkit instrumentation.
/// </remarks>
public sealed class {{Startup}}(IHostEnvironment environment, IConfiguration configuration)
    : JobStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
{
    protected override IServiceCollection ConfigureJobCustomServices(IServiceCollection services) =>
        services
            // Optional Serilog: add using Anarchy.Toolkit.Infrastructure.Telemetry.Serilog.Extensions.Microsoft.Extensions.DependencyInjection;
            // .AddSerilogTelemetry(logger => logger.WriteTo.Console())
            .UseModule(new ModuleLibBootstrap<ModuleAppSettings, AppSettings>(), Configuration, Environment)
            .AddScoped<JobService>(){{Worker}};
}
