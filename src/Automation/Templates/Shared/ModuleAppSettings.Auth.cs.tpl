using {{InfrastructureNamespace}}.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
using Microsoft.Extensions.DependencyInjection;

namespace {{BootstrapNamespace}}.DependencyInjection;

/// <summary>
/// Binds the shared <see cref="AppSettings"/> and registers it as itself, as <c>IAppSettings</c> and as
/// <c>IAuthServiceAppSettings</c>, which the toolkit's components resolve at runtime.
/// </summary>
public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>
{
    /// <inheritdoc />
    protected override IServiceCollection RegisterAdditionalTypesForSettings(IServiceCollection services) =>
        services.AddSingleton<IAuthServiceAppSettings>(sp => sp.GetRequiredService<AppSettings>());
}
