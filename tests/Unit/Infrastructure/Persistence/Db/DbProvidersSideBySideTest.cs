using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Core.Telemetry.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql.Service.Storage.Database.Mysql;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle.Service.Storage.Database.Oracle;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Service.Storage.Database.Postgres;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Testing.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using MySqlConnector;
using Npgsql;
using Oracle.ManagedDataAccess.Client;
using System.Data.Common;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Persistence.Db;

public class DbProvidersSideBySideTest
{
    private static readonly Uri Reader = new("tcp://reader.local");
    private static readonly Uri Writer = new("tcp://writer.local");

    private static IServiceCollection AddMysql(IServiceCollection services, IConfiguration configuration,
                                               MysqlResilienceOptions? resilience = null) =>
        services.UseModule(new ModuleMysql(
                _ => new MysqlConnectionOptions(Reader, Writer, "user", "secret", "orders", "+00:00", null, 30),
                _ => resilience ?? new MysqlResilienceOptions(3)),
            configuration, Mock.Of<IHostEnvironment>());

    private static IServiceCollection AddOracle(IServiceCollection services, IConfiguration configuration) =>
        services.UseModule(new ModuleOracle(
                _ => new OracleConnectionOptions(Reader, Writer, "user", "secret", "ORDERS", "UTC", null, 30),
                _ => new OracleResilienceOptions(3)),
            configuration, Mock.Of<IHostEnvironment>());

    private static IServiceCollection AddPostgres(IServiceCollection services, IConfiguration configuration) =>
        services.UseModule(new ModulePostgres(
                _ => new PostgresConnectionOptions(Reader, Writer, "user", "secret", "orders", "UTC", null, 30),
                _ => new PostgresResilienceOptions(3)),
            configuration, Mock.Of<IHostEnvironment>());

    private static ServiceProvider BuildAllProviders()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection().AddCoreTelemetry();
        AddMysql(services, configuration);
        AddOracle(services, configuration);
        AddPostgres(services, configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void ProvidersRegisteredTogether_ResolveTheirUnitOfWorkByKey()
    {
        using var provider = BuildAllProviders();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredKeyedService<IUnitOfWork>(ModuleMysql.UnitOfWorkKey)
            .Should().BeOfType<MysqlDbUnitOfWork>();
        scope.ServiceProvider.GetRequiredKeyedService<IUnitOfWork>(ModuleOracle.UnitOfWorkKey)
            .Should().BeOfType<OracleDbUnitOfWork>();
        scope.ServiceProvider.GetRequiredKeyedService<IUnitOfWork>(ModulePostgres.UnitOfWorkKey)
            .Should().BeOfType<PostgresDbUnitOfWork>();
    }

    [Fact]
    public void ProvidersRegisteredTogether_TheUnkeyedUnitOfWorkIsTheFirstProvidersOne()
    {
        using var provider = BuildAllProviders();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .Should().BeSameAs(scope.ServiceProvider.GetRequiredKeyedService<IUnitOfWork>(ModuleMysql.UnitOfWorkKey));
    }

    [Theory]
    [InlineData(DbServiceKeys.Writer)]
    [InlineData(DbServiceKeys.Reader)]
    public void ProvidersRegisteredTogether_ResolveTheirOwnPoliciesAndPools(string key)
    {
        using var provider = BuildAllProviders();

        provider.GetRequiredKeyedService<IStoragePolicy<MySqlConnection>>(key).Should().BeOfType<MysqlResilienceDbPolicy>();
        provider.GetRequiredKeyedService<IStoragePolicy<OracleConnection>>(key).Should().BeOfType<OracleResilienceDbPolicy>();
        provider.GetRequiredKeyedService<IStoragePolicy<NpgsqlConnection>>(key).Should().BeOfType<PostgresResilienceDbPolicy>();
        provider.GetRequiredKeyedService<IDbConnectionPool<MySqlConnection>>(key).Should().BeOfType<MysqlConnectionPool>();
        provider.GetRequiredKeyedService<IDbConnectionPool<OracleConnection>>(key).Should().BeOfType<OracleConnectionPool>();
        provider.GetRequiredKeyedService<IDbConnectionPool<NpgsqlConnection>>(key).Should().BeOfType<PostgresConnectionPool>();
    }

    [Fact]
    public void ProvidersRegisteredTogether_UnkeyedPoliciesAreEachProvidersWriter()
    {
        using var provider = BuildAllProviders();

        provider.GetRequiredService<IStoragePolicy<MySqlConnection>>()
            .Should().BeSameAs(provider.GetRequiredKeyedService<IStoragePolicy<MySqlConnection>>(ModuleMysql.WriterKey));
        provider.GetRequiredService<IStoragePolicy<OracleConnection>>()
            .Should().BeSameAs(provider.GetRequiredKeyedService<IStoragePolicy<OracleConnection>>(ModuleOracle.WriterKey));
        provider.GetRequiredService<IStoragePolicy<NpgsqlConnection>>()
            .Should().BeSameAs(provider.GetRequiredKeyedService<IStoragePolicy<NpgsqlConnection>>(ModulePostgres.WriterKey));
    }

    [Fact]
    public void SingleProvider_UnkeyedResolutionIsUnchanged()
    {
        var configuration = new ConfigurationBuilder().Build();
        using var provider = AddPostgres(new ServiceCollection().AddCoreTelemetry(), configuration).BuildServiceProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Should().BeOfType<PostgresDbUnitOfWork>();
        provider.GetRequiredService<IStoragePolicy<NpgsqlConnection>>()
            .Should().BeSameAs(provider.GetRequiredKeyedService<IStoragePolicy<NpgsqlConnection>>(DbServiceKeys.Writer));
    }

    [Fact]
    public void RegisterServices_KeepsServicesRegisteredBeforeTheModule()
    {
        var configuration = new ConfigurationBuilder().Build();
        var retryPolicyBuilder = Mock.Of<IAsyncRetryPolicyBuilder<MySqlConnection>>();
        var services = new ServiceCollection().AddCoreTelemetry().AddSingleton(retryPolicyBuilder);

        using var provider = AddMysql(services, configuration).BuildServiceProvider();

        provider.GetRequiredService<IAsyncRetryPolicyBuilder<MySqlConnection>>().Should().BeSameAs(retryPolicyBuilder);
    }

    [Fact]
    public void RegisterServices_ReplacesOptionsRegisteredBeforeTheModule()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection().AddCoreTelemetry().AddSingleton(new MysqlResilienceOptions(1));

        using var provider = AddMysql(services, configuration, new MysqlResilienceOptions(7)).BuildServiceProvider();

        provider.GetRequiredService<MysqlResilienceOptions>().RetryCount.Should().Be(7);
    }

    [Theory]
    [InlineData(DbServiceKeys.Writer)]
    [InlineData(DbServiceKeys.Reader)]
    public async Task Metrics_OfThePoolsAndPoliciesOfEachProvider_CarryTheirKey(string key)
    {
        using var capture = new TestTelemetry();
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection().AddTestTelemetry(capture);
        AddMysql(services, configuration);
        AddOracle(services, configuration);
        AddPostgres(services, configuration);
        await using var provider = services.BuildServiceProvider();

        await UsePoolAndPolicyAsync(provider, key, new MySqlConnection());
        await UsePoolAndPolicyAsync(provider, key, new OracleConnection());
        await UsePoolAndPolicyAsync(provider, key, new NpgsqlConnection());

        foreach (var name in new[] { "mysql", "oracle", "postgres" })
        {
            capture.Metrics.Series($"{name}_connection_pool.release_async.release", new("result", "disposed"), new("pool", key))
                .Should().ContainSingle();
            capture.Metrics.Series($"{name}_resilience_db_policy.execute_async.query_time", new("success", true), new("pool", key))
                .Should().ContainSingle();
        }
    }

    // The connections stay closed: the policy only runs its callback, and the pool disposes instead of pooling.
    private static async Task UsePoolAndPolicyAsync<TConnection>(IServiceProvider provider, string key, TConnection connection)
        where TConnection : DbConnection
    {
        var token = TestContext.Current.CancellationToken;
        var envelope = new DbConnectionEnvelope<TConnection>(connection, DataStorageInstanceType.Writer);
        var policy = provider.GetRequiredKeyedService<IStoragePolicy<TConnection>>(key);

        await provider.GetRequiredService<IAsyncFlowContext<StorageConnectionEnvelopeBase<TConnection>>>()
            .RunAsync(envelope, () => policy.ExecuteAsync((_, _) => Task.FromResult(true), "Orders.Load", token), token);
        await provider.GetRequiredKeyedService<IDbConnectionPool<TConnection>>(key).ReleaseAsync(envelope, token);
    }
}
