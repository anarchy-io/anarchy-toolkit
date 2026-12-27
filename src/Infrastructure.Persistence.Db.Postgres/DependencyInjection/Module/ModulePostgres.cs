using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Service.Storage.Database.Postgres;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.DependencyInjection.Module;

/// <summary>
/// Registers the PostgreSQL persistence stack: connection string, keyed <c>writer</c>/<c>reader</c> connection pools
/// and storage policies, the retry policy builder, the async flow context and the <see cref="IUnitOfWork"/>.
/// The unkeyed <see cref="IStoragePolicy{TStorage}"/> resolves to the writer policy.
/// </summary>
/// <remarks>
/// Requires an <see cref="AppTelemetry"/> registration. The options are resolved from the application's configuration
/// through the given factories, so the module makes no assumption about section names or settings types.
/// </remarks>
/// <param name="connectionOptions">Factory building the connection options from <see cref="IConfiguration"/>.</param>
/// <param name="resilienceOptions">Factory building the resilience (retry) options from <see cref="IConfiguration"/>.</param>
/// <example>
/// <code language="csharp">
/// var module = new ModulePostgres(
///     cfg =&gt; cfg.GetSection("Database").Get&lt;PostgresConnectionOptions&gt;()!,
///     cfg =&gt; new PostgresResilienceOptions(RetryCount: 3));
/// module.RegisterServices(builder.Services, builder.Configuration, builder.Environment);
///
/// // In a repository: unkeyed policy = writer; [FromKeyedServices(ModulePostgres.ReaderKey)] = reader.
/// // With several providers: [FromKeyedServices(ModulePostgres.UnitOfWorkKey)] IUnitOfWork unitOfWork.
/// </code>
/// </example>
public sealed class ModulePostgres(
    Func<IConfiguration, PostgresConnectionOptions> connectionOptions,
    Func<IConfiguration, PostgresResilienceOptions> resilienceOptions) : IDependencyInjectionModule
{
    /// <summary>
    /// Key of the PostgreSQL <see cref="IUnitOfWork"/>: <c>postgres</c>. Resolve it with
    /// <c>[FromKeyedServices(ModulePostgres.UnitOfWorkKey)]</c> when several providers are registered.
    /// </summary>
    public const string UnitOfWorkKey = "postgres";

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
        services.TryAddSingleton<PostgresConnectionString>();
        services.TryAddSingleton<IAsyncRetryPolicyBuilder<NpgsqlConnection>, PostgresAsyncRetryPolicyBuilder>();
        services.TryAddSingleton<IAsyncFlowContext<StorageConnectionEnvelopeBase<NpgsqlConnection>>,
            AsyncLocalFlowContext<StorageConnectionEnvelopeBase<NpgsqlConnection>>>();
        services.TryAddKeyedScoped<IUnitOfWork, PostgresDbUnitOfWork>(UnitOfWorkKey);
        services.TryAddScoped<IUnitOfWork>(sp => sp.GetRequiredKeyedService<IUnitOfWork>(UnitOfWorkKey));
        services.TryAddSingleton<IStoragePolicy<NpgsqlConnection>>(sp =>
            sp.GetRequiredKeyedService<IStoragePolicy<NpgsqlConnection>>(WriterKey));

        RegisterInstance(services, DataStorageInstanceType.Writer);
        RegisterInstance(services, DataStorageInstanceType.Reader);
        services.AddConnectionPoolSnapshotParticipant<NpgsqlConnection>();

        return services;
    }

    private static void RegisterInstance(IServiceCollection services, DataStorageInstanceType instanceType)
    {
        var key = instanceType.ToDescription();

        services.TryAddKeyedSingleton<IDbConnectionPool<NpgsqlConnection>>(key,
            (sp, _) => new PostgresConnectionPool(
                instanceType,
                sp.GetRequiredService<PostgresConnectionString>(),
                sp.GetService<AppTelemetry>(),
                key));
        services.TryAddKeyedSingleton<IStoragePolicy<NpgsqlConnection>>(key,
            (sp, _) => new PostgresResilienceDbPolicy(
                sp.GetRequiredService<IAsyncRetryPolicyBuilder<NpgsqlConnection>>(),
                sp.GetRequiredKeyedService<IDbConnectionPool<NpgsqlConnection>>(key),
                sp.GetRequiredService<IAsyncFlowContext<StorageConnectionEnvelopeBase<NpgsqlConnection>>>(),
                sp.GetRequiredService<AppTelemetry>(),
                key));
    }
}
