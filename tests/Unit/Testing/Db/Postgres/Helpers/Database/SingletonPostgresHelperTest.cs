using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Testing.Db.Postgres.Helpers.Database;
using AwesomeAssertions;
using Npgsql;
using System.Collections.Concurrent;
using System.Reflection;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Db.Postgres.Helpers.Database;

public sealed class SingletonPostgresHelperTest
{
    [Fact]
    public void Fixtures_ReuseTheFirstSettingsUntilForceRefresh()
    {
        Reset();
        try
        {
            var settings = CreateSettings("first", 1);
            var replacementSettings = CreateSettings("second", 4);
            var pool = SingletonPostgresHelper.ConnectionPoolFixture(settings);
            var retryBuilder = SingletonPostgresHelper.RetryPolicyBuilder(settings);
            var policy = SingletonPostgresHelper.DbPolicyFixture(settings);

            SingletonPostgresHelper.ConnectionPoolFixture(replacementSettings).Should().BeSameAs(pool);
            SingletonPostgresHelper.RetryPolicyBuilder(replacementSettings).Should().BeSameAs(retryBuilder);
            SingletonPostgresHelper.DbPolicyFixture(replacementSettings).Should().BeSameAs(policy);

            var refreshedRetryBuilder = SingletonPostgresHelper.RetryPolicyBuilder(replacementSettings, true);
            refreshedRetryBuilder.Should().NotBeSameAs(retryBuilder);
            var policyAfterRetryRefresh = SingletonPostgresHelper.DbPolicyFixture(replacementSettings);
            policyAfterRetryRefresh.Should().NotBeSameAs(policy);
            SingletonPostgresHelper.ConnectionPoolFixture(replacementSettings).Should().BeSameAs(pool);

            var refreshedPool = SingletonPostgresHelper.ConnectionPoolFixture(replacementSettings, true);
            refreshedPool.Should().NotBeSameAs(pool);
            var policyAfterPoolRefresh = SingletonPostgresHelper.DbPolicyFixture(replacementSettings);
            policyAfterPoolRefresh.Should().NotBeSameAs(policyAfterRetryRefresh);

            var refreshedPolicy = SingletonPostgresHelper.DbPolicyFixture(replacementSettings, true);
            refreshedPolicy.Should().NotBeSameAs(policyAfterPoolRefresh);
            SingletonPostgresHelper.ConnectionPoolFixture(replacementSettings).Should().NotBeSameAs(refreshedPool);
            SingletonPostgresHelper.RetryPolicyBuilder(replacementSettings).Should().NotBeSameAs(refreshedRetryBuilder);
        }
        finally
        {
            Reset();
        }
    }

    [Fact]
    public void ConcurrentFixtureCreation_ReturnsOneCachedGraph()
    {
        Reset();
        try
        {
            var settings = CreateSettings("concurrent", 2);
            var policies = new ConcurrentBag<IStoragePolicy<NpgsqlConnection>>();

            Parallel.For(0, 64, _ => policies.Add(SingletonPostgresHelper.DbPolicyFixture(settings)));

            policies.Should().OnlyContain(policy => ReferenceEquals(policy, policies.First()));
        }
        finally
        {
            Reset();
        }
    }

    [Fact]
    public async Task PolicyForceRefresh_RetiresPoolWithoutDisruptingAnInFlightOperationOrOldReference()
    {
        Reset();
        try
        {
            var settings = CreateSettings("retirement", 1);
            var oldPool = new InFlightPool();
            SetField("_connectionPool", oldPool);
            var oldPolicy = SingletonPostgresHelper.DbPolicyFixture(settings);
            var inFlight = oldPolicy.ExecuteAsync(
                (_, _) => Task.FromResult(42),
                operationName: "in_flight",
                cancellationToken: TestContext.Current.CancellationToken);

            var refreshedPolicy = SingletonPostgresHelper.DbPolicyFixture(settings, true);

            refreshedPolicy.Should().NotBeSameAs(oldPolicy);
            oldPool.DestroyCount.Should().Be(1);
            oldPool.DisposeCount.Should().Be(0);
            inFlight.IsCompleted.Should().BeFalse();

            oldPool.CompleteConnect();
            (await inFlight).Should().Be(42);
            var later = oldPool.ConnectAsync(TestContext.Current.CancellationToken);
            oldPool.CompleteConnect();
            await later;
        }
        finally
        {
            Reset();
        }
    }

    private static Settings CreateSettings(string suffix, int retryCount) => new()
    {
        Postgres = new DbConnectionSettings
        {
            HostReader = new Uri($"tcp://reader-{suffix}.local"),
            HostWriter = new Uri($"tcp://writer-{suffix}.local"),
            Username = "user",
            Password = "secret",
            DbName = "orders",
            TimeZone = "+00:00"
        },
        Resilience = new ResilienceSettings { RetryCount = retryCount }
    };

    private static void Reset()
    {
        var pool = GetField<IDbConnectionPool<NpgsqlConnection>>("_connectionPool");
        pool?.DestroyAsync().GetAwaiter().GetResult();
        SetField("_connectionPool", null);
        SetField("_retryPolicyBuilder", null);
        SetField("_dbPolicy", null);
    }

    private static T? GetField<T>(string name)
    {
        return (T?)typeof(SingletonPostgresHelper).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
    }

    private static void SetField(string name, object? value)
    {
        typeof(SingletonPostgresHelper).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, value);
    }

    private sealed class Settings : IPostgresAppSettings, IResilienceAppSettings
    {
        public DbConnectionSettings Postgres { get; init; } = null!;
        public ResilienceSettings Resilience { get; init; } = null!;
    }

    private sealed class InFlightPool : IDbConnectionPool<NpgsqlConnection>, IDisposable
    {
        private TaskCompletionSource<StorageConnectionEnvelopeBase<NpgsqlConnection>>? _connect;

        public int DestroyCount { get; private set; }
        public int DisposeCount { get; private set; }

        public Task<StorageConnectionEnvelopeBase<NpgsqlConnection>> ConnectAsync(CancellationToken? cancellationToken = null)
        {
            _connect = new TaskCompletionSource<StorageConnectionEnvelopeBase<NpgsqlConnection>>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            return _connect.Task;
        }

        public Task ReleaseAsync(StorageConnectionEnvelopeBase<NpgsqlConnection> connection,
            CancellationToken? cancellationToken = null) => Task.CompletedTask;

        public Task DestroyAsync(CancellationToken? cancellationToken = null)
        {
            DestroyCount++;
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            DisposeCount++;
        }

        public StorageConnectionEnvelopeBase<NpgsqlConnection> CompleteConnect()
        {
            var envelope = new PostgresConnectionEnvelope(new NpgsqlConnection(), DataStorageInstanceType.Writer);
            _connect!.SetResult(envelope);
            return envelope;
        }
    }

}
