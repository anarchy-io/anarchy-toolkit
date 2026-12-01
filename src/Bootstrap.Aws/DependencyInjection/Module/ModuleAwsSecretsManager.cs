using Amazon.SecretsManager;
using Anarchy.Toolkit.Bootstrap.Aws.Service.AppSecret;
using Anarchy.Toolkit.Bootstrap.Core.Service;
using Anarchy.Toolkit.Core.Composition.Module;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Bootstrap.Aws.DependencyInjection.Module;

/// <summary>
/// Registers AWS Secrets Manager as the <see cref="ISecretManagementService"/>.
/// </summary>
/// <remarks>
/// Registers <see cref="SecretsManagerSecretService"/> and a default <see cref="AmazonSecretsManagerClient"/>
/// (credentials and region from the default AWS SDK chain) as singletons with <c>TryAdd</c>, so earlier registrations
/// of <see cref="ISecretManagementService"/> or <see cref="IAmazonSecretsManager"/> win.
/// </remarks>
public sealed class ModuleAwsSecretsManager : IDependencyInjectionModule
{
    /// <inheritdoc />
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment)
    {
        services.TryAddSingleton<IAmazonSecretsManager>(_ => new AmazonSecretsManagerClient());
        services.TryAddSingleton<ISecretManagementService, SecretsManagerSecretService>();
        return services;
    }
}
