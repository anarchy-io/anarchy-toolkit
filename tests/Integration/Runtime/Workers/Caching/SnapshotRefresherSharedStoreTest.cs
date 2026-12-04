using Amazon.DynamoDBv2;
using Amazon.Runtime;
using Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;
using Anarchy.Toolkit.Infrastructure.Caching.DynamoDb.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Caching.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Caching.Redis.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Caching.Service;
using Anarchy.Toolkit.Runtime.Workers.Caching.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Caching.Service;
using AwesomeAssertions;
using AWS.DistributedCacheProvider;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Anarchy.Toolkit.Tests.Integration.Runtime.Workers.Caching;

// Needs the Compose environment: anarchy-cache-redis (localhost:6379) and the DynamoDB API of anarchy-infra-aws
// (Moto, localhost:4566).
public class SnapshotRefresherSharedStoreTest
{
    public enum Store
    {
        Redis,
        DynamoDb
    }

    private const string MotoEndpoint = "http://localhost:4566";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Store.Redis)]
    [InlineData(Store.DynamoDb)]
    public async Task Refresher_StoresTheSnapshot_ForAnotherProcessToRead(Store store)
    {
        var options = new SnapshotCacheOptions<Carriers>
        {
            Key = $"snapshot:integration:{Guid.NewGuid():N}",
            LocalCacheExpiration = TimeSpan.FromSeconds(1)
        };

        await using var writer = Build(store, services => services
            .AddSnapshotCache(options)
            .AddSnapshotLoader<Carriers, CarriersLoader>());
        await using var reader = Build(store, services => services.AddSnapshotCache(options));

        var worker = writer.GetServices<IHostedService>().Single();
        await worker.StartAsync(Ct); // preloads every snapshot
        await worker.StopAsync(Ct);

        var snapshot = await reader.GetRequiredService<ISnapshotCache<Carriers>>().GetAsync(Ct);
        snapshot.Should().NotBeNull();
        snapshot.Value.Names.Should().Equal("ups", "dhl");
    }

    private static ServiceProvider Build(Store store, Action<IServiceCollection> configure)
    {
        var configuration = new ConfigurationBuilder().Build();
        var environment = new HostingEnvironment { EnvironmentName = "Testing" };
        var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration);

        if (store == Store.Redis)
        {
            new ModuleRedisCache(_ => new RedisCacheOptions { Configuration = "localhost:6379", InstanceName = "anarchy-tests:" })
                .RegisterServices(services, configuration, environment);
        }
        else
        {
            services.AddSingleton<IAmazonDynamoDB>(new AmazonDynamoDBClient(new BasicAWSCredentials("test", "test"),
                new AmazonDynamoDBConfig { ServiceURL = MotoEndpoint, AuthenticationRegion = "eu-west-1" }));
            new ModuleDynamoDbCache(_ => new DynamoDBDistributedCacheOptions
            {
                TableName = "anarchy-tests-snapshots",
                CreateTableIfNotExists = true,
                PartitionKeyName = "id",
                TTLAttributeName = "ttl"
            }).RegisterServices(services, configuration, environment);
        }

        configure(services);
        return services.BuildServiceProvider();
    }

    public sealed record Carriers(string[] Names);

    public sealed class CarriersLoader : ISnapshotLoader<Carriers>
    {
        public Task<Carriers> LoadAsync(CancellationToken? cancellationToken = null) =>
            Task.FromResult(new Carriers(["ups", "dhl"]));
    }
}
