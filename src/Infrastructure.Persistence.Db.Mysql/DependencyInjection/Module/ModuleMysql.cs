using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql.Service.Storage.Database.Mysql;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MySqlConnector;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Mysql.DependencyInjection.Module;

/// <summary>Registers MySQL writer/reader pools and policies, retries and unit of work. Requires application telemetry.</summary>
/// <param name="connectionOptions">Factory building the connection options from <see cref="IConfiguration"/>.</param>
/// <param name="resilienceOptions">Factory building the resilience (retry) options from <see cref="IConfiguration"/>.</param>
/// <example>
/// <code language="csharp">
/// var module = new ModuleMysql(
///     cfg =&gt; cfg.GetSection("Database").Get&lt;MysqlConnectionOptions&gt;()!,
///     cfg =&gt; new MysqlResilienceOptions(RetryCount: 3));
/// module.RegisterServices(builder.Services, builder.Configuration, builder.Environment);
///
/// // In a repository: unkeyed policy = writer; [FromKeyedServices(ModuleMysql.ReaderKey)] = reader.
/// // With several providers: [FromKeyedServices(ModuleMysql.UnitOfWorkKey)] IUnitOfWork unitOfWork.
/// </code>
/// </example>
public sealed class ModuleMysql(
    Func<IConfiguration, MysqlConnectionOptions> connectionOptions,
    Func<IConfiguration, MysqlResilienceOptions> resilienceOptions) : IDependencyInjectionModule
{
    /// <summary>
    /// Key of the MySQL <see cref="IUnitOfWork"/>: <c>mysql</c>. Resolve it with
    /// <c>[FromKeyedServices(ModuleMysql.UnitOfWorkKey)]</c> when several providers are registered.
    /// </summary>
    public const string UnitOfWorkKey = "mysql";

    /// <summary>Key of the writer connection pool and storage policy (<see cref="DbServiceKeys.Writer"/>).</summary>
    public const string WriterKey = DbServiceKeys.Writer;

    /// <summary>Key of the reader connection pool and storage policy (<see cref="DbServiceKeys.Reader"/>).</summary>
    public const string ReaderKey = DbServiceKeys.Reader;

    /// <inheritdoc/>
    /// <remarks>
    /// The options returned by the factories replace earlier registrations of the same options type; every other
    /// service is added only when not registered yet, so a registration made before the module wins. The unkeyed
    /// <see cref="IUnitOfWork"/> is the first provider module's; the keyed one (<see cref="UnitOfWorkKey"/>) is
    /// always this provider's.
    /// </remarks>
    public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                               IHostEnvironment environment)
    {
        services.Replace(ServiceDescriptor.Singleton(connectionOptions(configuration)));
        services.Replace(ServiceDescriptor.Singleton(resilienceOptions(configuration)));
        services.TryAddSingleton<MysqlConnectionString>();
        services.TryAddSingleton<IAsyncRetryPolicyBuilder<MySqlConnection>, MysqlAsyncRetryPolicyBuilder>();
        services.TryAddSingleton<IAsyncFlowContext<StorageConnectionEnvelopeBase<MySqlConnection>>,
            AsyncLocalFlowContext<StorageConnectionEnvelopeBase<MySqlConnection>>>();
        services.TryAddKeyedScoped<IUnitOfWork, MysqlDbUnitOfWork>(UnitOfWorkKey);
        services.TryAddScoped<IUnitOfWork>(sp => sp.GetRequiredKeyedService<IUnitOfWork>(UnitOfWorkKey));
        services.TryAddSingleton<IStoragePolicy<MySqlConnection>>(sp =>
            sp.GetRequiredKeyedService<IStoragePolicy<MySqlConnection>>(WriterKey));

        RegisterInstance(services, DataStorageInstanceType.Writer);
        RegisterInstance(services, DataStorageInstanceType.Reader);
        services.AddConnectionPoolSnapshotParticipant<MySqlConnection>();

        return services;
    }

    private static void RegisterInstance(IServiceCollection services, DataStorageInstanceType instanceType)
    {
        var key = instanceType.ToDescription();

        services.TryAddKeyedSingleton<IDbConnectionPool<MySqlConnection>>(key,
            (sp, _) => new MysqlConnectionPool(
                instanceType,
                sp.GetRequiredService<MysqlConnectionString>(),
                sp.GetService<AppTelemetry>(),
                key));
        services.TryAddKeyedSingleton<IStoragePolicy<MySqlConnection>>(key,
            (sp, _) => new MysqlResilienceDbPolicy(
                sp.GetRequiredService<IAsyncRetryPolicyBuilder<MySqlConnection>>(),
                sp.GetRequiredKeyedService<IDbConnectionPool<MySqlConnection>>(key),
                sp.GetRequiredService<IAsyncFlowContext<StorageConnectionEnvelopeBase<MySqlConnection>>>(),
                sp.GetRequiredService<AppTelemetry>(),
                key));
    }
}
