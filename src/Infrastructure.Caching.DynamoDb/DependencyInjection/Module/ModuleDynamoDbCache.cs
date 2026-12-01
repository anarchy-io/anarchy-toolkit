using Anarchy.Toolkit.Core.Composition.Module;
using AWS.DistributedCacheProvider;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Infrastructure.Caching.DynamoDb.DependencyInjection.Module;

/// <summary>
/// Registers DynamoDB as the <c>IDistributedCache</c>, the shared layer of the snapshot caches.
/// </summary>
/// <remarks>
/// The provider resolves <c>IAmazonDynamoDB</c> from the container and adds one from the default AWS options when none
/// is registered; register your own client first to point it at another endpoint, such as DynamoDB Local.
/// </remarks>
/// <param name="options">Builds the DynamoDB cache options from the application's configuration.</param>
/// <example>
/// <code language="csharp">
/// var module = new ModuleDynamoDbCache(cfg =&gt; new DynamoDBDistributedCacheOptions
/// {
///     TableName = cfg["Cache:Table"],
///     PartitionKeyName = "id",
///     TTLAttributeName = "ttl"
/// });
/// </code>
/// </example>
public sealed class ModuleDynamoDbCache(Func<IConfiguration, DynamoDBDistributedCacheOptions> options)
    : IDependencyInjectionModule
{
    private readonly Func<IConfiguration, DynamoDBDistributedCacheOptions> _options =
        options ?? throw new ArgumentNullException(nameof(options));

    /// <inheritdoc />
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment)
    {
        var configured = _options(configuration) ?? throw new InvalidOperationException(
            $"The {nameof(ModuleDynamoDbCache)} options factory returned no options.");

        return services.AddAWSDynamoDBDistributedCache(target => {
            target.TableName = configured.TableName;
            target.CreateTableIfNotExists = configured.CreateTableIfNotExists;
            target.UseConsistentReads = configured.UseConsistentReads;
            target.PartitionKeyName = configured.PartitionKeyName;
            target.PartitionKeyPrefix = configured.PartitionKeyPrefix;
            target.TTLAttributeName = configured.TTLAttributeName;
        });
    }
}
