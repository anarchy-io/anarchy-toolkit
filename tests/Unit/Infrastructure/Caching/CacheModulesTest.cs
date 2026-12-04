using Anarchy.Toolkit.Infrastructure.Caching.DynamoDb.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Caching.Redis.DependencyInjection.Module;
using AwesomeAssertions;
using AWS.DistributedCacheProvider;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Caching;

public class CacheModulesTest
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Cache:Redis"] = "localhost:6379", ["Cache:Table"] = "snapshots" })
        .Build();

    [Fact]
    public void ModuleRedisCache_RegistersTheDistributedCacheWithTheCallersOptions()
    {
        var services = new ServiceCollection();

        new ModuleRedisCache(cfg => new RedisCacheOptions { Configuration = cfg["Cache:Redis"], InstanceName = "app:" })
            .RegisterServices(services, Configuration, Mock.Of<IHostEnvironment>());

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
        options.Configuration.Should().Be("localhost:6379");
        options.InstanceName.Should().Be("app:");
        services.Should().Contain(d => d.ServiceType == typeof(IDistributedCache));
    }

    [Fact]
    public void ModuleDynamoDbCache_RegistersTheDistributedCacheWithTheCallersOptions()
    {
        var services = new ServiceCollection();

        new ModuleDynamoDbCache(cfg => new DynamoDBDistributedCacheOptions
        {
            TableName = cfg["Cache:Table"],
            PartitionKeyName = "id",
            TTLAttributeName = "ttl"
        })
            .RegisterServices(services, Configuration, Mock.Of<IHostEnvironment>());

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<DynamoDBDistributedCacheOptions>>().Value;
        options.TableName.Should().Be("snapshots");
        options.PartitionKeyName.Should().Be("id");
        options.TTLAttributeName.Should().Be("ttl");
        services.Should().Contain(d => d.ServiceType == typeof(IDistributedCache));
    }

    [Fact]
    public void Modules_RejectAMissingOptionsFactory()
    {
        FluentActions.Invoking(() => new ModuleRedisCache(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ModuleDynamoDbCache(null!)).Should().Throw<ArgumentNullException>();
    }
}
