using {{InfrastructureNamespace}}.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace {{BootstrapNamespace}}.DependencyInjection;

/// <summary>
/// Binds the shared <see cref="AppSettings"/> and registers it as itself and as <c>IAppSettings</c>, which the
/// toolkit's components resolve at runtime. Override <c>RegisterAdditionalTypesForSettings</c> to expose
/// further capability interfaces.
/// </summary>
public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>
{
    protected override IServiceCollection RegisterAdditionalTypesForSettings(IServiceCollection services)
    {
        if (typeof(IAuthServiceAppSettings).IsAssignableFrom(typeof(AppSettings)))
        {
            services.TryAddSingleton<IAuthServiceAppSettings>(sp =>
                (IAuthServiceAppSettings)(object)sp.GetRequiredService<AppSettings>());
        }

        return services;
    }
}
