using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;

/// <summary>Registers a settings module once when it is shared by a host and a composition module.</summary>
public static class AppSettingsRegistrationExtensions
{
    /// <summary>Applies the specified settings module unless this collection has already applied it.</summary>
    /// <typeparam name="TModule">The settings module.</typeparam>
    /// <typeparam name="TSettings">The application settings.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="environment">The hosting environment.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection UseAppSettingsModuleOnce<TModule, TSettings>(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
        where TModule : class, IAppSettingsDiModule<TSettings>, new()
        where TSettings : class, IAppSettings
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(Registration<TModule, TSettings>)))
        {
            return services;
        }

        services.UseModule<TModule>(configuration, environment);
        services.AddSingleton(new Registration<TModule, TSettings>());
        return services;
    }

    private sealed class Registration<TModule, TSettings> { }
}
