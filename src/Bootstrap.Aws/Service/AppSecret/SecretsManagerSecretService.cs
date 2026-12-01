using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Anarchy.Toolkit.Bootstrap.Core.Service;
using Anarchy.Toolkit.Bootstrap.Service.AppSecret.Exceptions;
using System.Collections.Concurrent;

namespace Anarchy.Toolkit.Bootstrap.Aws.Service.AppSecret;

/// <summary>
/// <see cref="ISecretManagementService"/> that reads secrets from AWS Secrets Manager, caching them for the lifetime of
/// the instance.
/// </summary>
/// <remarks>
/// The value passed to <see cref="DecryptStringAsync"/> is the secret name or ARN. Register it with
/// <see cref="DependencyInjection.Module.ModuleAwsSecretsManager"/>.
/// </remarks>
/// <param name="secretsManager">The AWS Secrets Manager client.</param>
public sealed class SecretsManagerSecretService(IAmazonSecretsManager secretsManager) : ISecretManagementService
{
    private readonly ConcurrentDictionary<string, string> _secretCache = new();

    /// <summary>
    /// Gets the string value of a secret, from the cache when available.
    /// </summary>
    /// <param name="value">The secret name or ARN.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>The secret string value.</returns>
    /// <exception cref="SecretNotFoundException">Thrown if the secret has no string value.</exception>
    /// <exception cref="SecretRetrievalException">Thrown if retrieving the secret fails for any other reason.</exception>
    public async Task<string> DecryptStringAsync(string value, CancellationToken? cancellationToken = null)
    {
        try
        {
            if (_secretCache.TryGetValue(value, out var cachedSecret))
            {
                return cachedSecret;
            }

            var secretResponse = await secretsManager.GetSecretValueAsync(
                new GetSecretValueRequest { SecretId = value },
                cancellationToken ?? CancellationToken.None);

            var secretValue = secretResponse.SecretString ?? throw new SecretNotFoundException(value);

            _secretCache.TryAdd(value, secretValue);

            return secretValue;
        }
        catch (Exception e) when (e is not SecretNotFoundException)
        {
            throw new SecretRetrievalException(value, e);
        }
    }
}
