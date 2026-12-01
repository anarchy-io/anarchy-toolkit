using Amazon.SecretsManager;
using Anarchy.Toolkit.Bootstrap.Aws.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Bootstrap.Service.AppSecret.Exceptions;

namespace Anarchy.Toolkit.Bootstrap.Aws.Service.AppSecret;

/// <summary>
/// Process-wide reader of AWS Secrets Manager secrets with an in-memory cache.
/// </summary>
/// <remarks>
/// Uses a lazily created <see cref="SecretsManagerSecretService"/> over a default <c>AmazonSecretsManagerClient</c>
/// (credentials and region from the default AWS SDK chain). Secrets are cached for the lifetime of the process without
/// expiration. Typically accessed through <c>IHostEnvironment.GetAwsSecretValue</c> in
/// <see cref="AwsHostEnvironmentExtensions"/>. Inside the container, prefer registering
/// <see cref="SecretsManagerSecretService"/> with <see cref="DependencyInjection.Module.ModuleAwsSecretsManager"/>.
/// </remarks>
public class SecretManagerManagementService
{
    private static readonly Lazy<SecretsManagerSecretService> Instance =
        new(() => new SecretsManagerSecretService(new AmazonSecretsManagerClient()));

    private SecretManagerManagementService()
    {
    }

    /// <summary>
    /// Gets the string value of a secret, from the cache when available.
    /// </summary>
    /// <remarks>Blocks synchronously on the asynchronous AWS call; intended for startup/configuration time.</remarks>
    /// <param name="secretName">The secret name or ARN.</param>
    /// <returns>The secret string value.</returns>
    /// <exception cref="SecretNotFoundException">Thrown if the secret has no string value.</exception>
    /// <exception cref="SecretRetrievalException">Thrown if retrieving the secret fails for any other reason.</exception>
    public static string GetSecretWithCache(string secretName)
    {
        return Instance.Value.DecryptStringAsync(secretName)
            .GetAwaiter()
            .GetResult();
    }
}
