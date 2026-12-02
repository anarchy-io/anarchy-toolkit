using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;

namespace Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;

[Obsolete("Use `Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.ModuleLibBootstrap` instead")]
public class ModuleLibConfiguration<TAppSettingsDiModule, TAppSettings>
    : ModuleLibBootstrap<TAppSettingsDiModule, TAppSettings>
    where TAppSettingsDiModule : class, IAppSettingsDiModule<TAppSettings>, new()
    where TAppSettings : class, IAppSettings;
