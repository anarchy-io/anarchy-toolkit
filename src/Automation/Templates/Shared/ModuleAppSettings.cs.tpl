using {{InfrastructureNamespace}}.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;

namespace {{BootstrapNamespace}}.DependencyInjection;

/// <summary>
/// Binds the shared <see cref="AppSettings"/> and registers it as itself and as <c>IAppSettings</c>, which the
/// toolkit's components resolve at runtime. Override <c>RegisterAdditionalTypesForSettings</c> to expose
/// further capability interfaces.
/// </summary>
public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>;
