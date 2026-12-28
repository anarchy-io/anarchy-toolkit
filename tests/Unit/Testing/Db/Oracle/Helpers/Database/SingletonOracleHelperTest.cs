using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Storage.Database;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle.Entity.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Testing.Db.Oracle.Helpers.Database;
using AwesomeAssertions;
using Oracle.ManagedDataAccess.Client;
using System.Collections.Concurrent;
using System.Reflection;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Db.Oracle.Helpers.Database;

public sealed class SingletonOracleHelperTest
{
    [Fact]
    public void Fixtures_ReuseTheFirstSettingsUntilForceRefresh()
    {
        Reset();
        try
        {
            var settings = CreateSettings("first", 1);
            var replacementSettings = CreateSettings("second", 4);
            var pool = SingletonOracleHelper.ConnectionPoolFixture(settings);
            var retryBuilder = SingletonOracleHelper.RetryPolicyBuilder(settings);
            var policy = SingletonOracleHelper.DbPolicyFixture(settings);

            SingletonOracleHelper.ConnectionPoolFixture(replacementSettings).Should().BeSameAs(pool);
            SingletonOracleHelper.RetryPolicyBuilder(replacementSettings).Should().BeSameAs(retryBuilder);
            SingletonOracleHelper.DbPolicyFixture(replacementSettings).Should().BeSameAs(policy);

            var refreshedRetryBuilder = SingletonOracleHelper.RetryPolicyBuilder(replacementSettings, true);
            refreshedRetryBuilder.Should().NotBeSameAs(retryBuilder);
            var policyAfterRetryRefresh = SingletonOracleHelper.DbPolicyFixture(replacementSettings);
            policyAfterRetryRefresh.Should().NotBeSameAs(policy);
            SingletonOracleHelper.ConnectionPoolFixture(replacementSettings).Should().BeSameAs(pool);

            var refreshedPool = SingletonOracleHelper.ConnectionPoolFixture(replacementSettings, true);
            refreshedPool.Should().NotBeSameAs(pool);
            var policyAfterPoolRefresh = SingletonOracleHelper.DbPolicyFixture(replacementSettings);
            policyAfterPoolRefresh.Should().NotBeSameAs(policyAfterRetryRefresh);

            var refreshedPolicy = SingletonOracleHelper.DbPolicyFixture(replacementSettings, true);
            refreshedPolicy.Should().NotBeSameAs(policyAfterPoolRefresh);
            SingletonOracleHelper.ConnectionPoolFixture(replacementSettings).Should().NotBeSameAs(refreshedPool);
            SingletonOracleHelper.RetryPolicyBuilder(replacementSettings).Should().NotBeSameAs(refreshedRetryBuilder);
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
            var policies = new ConcurrentBag<IStoragePolicy<OracleConnection>>();

            Parallel.For(0, 64, _ => policies.Add(SingletonOracleHelper.DbPolicyFixture(settings)));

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
            var oldPolicy = SingletonOracleHelper.DbPolicyFixture(settings);
            var inFlight = oldPolicy.ExecuteAsync(
                (_, _) => Task.FromResult(42),
                operationName: "in_flight",
                cancellationToken: TestContext.Current.CancellationToken);

            var refreshedPolicy = SingletonOracleHelper.DbPolicyFixture(settings, true);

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
        Oracle = new DbConnectionSettings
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
        var pool = GetField<IDbConnectionPool<OracleConnection>>("_connectionPool");
        pool?.DestroyAsync().GetAwaiter().GetResult();
        SetField("_connectionPool", null);
        SetField("_retryPolicyBuilder", null);
        SetField("_dbPolicy", null);
    }

    private static T? GetField<T>(string name)
    {
        return (T?)typeof(SingletonOracleHelper).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
    }

    private static void SetField(string name, object? value)
    {
        typeof(SingletonOracleHelper).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, value);
    }

    private sealed class Settings : IOracleAppSettings, IResilienceAppSettings
    {
        public DbConnectionSettings Oracle { get; init; } = null!;
        public ResilienceSettings Resilience { get; init; } = null!;
    }

    private sealed class InFlightPool : IDbConnectionPool<OracleConnection>, IDisposable
    {
        private TaskCompletionSource<StorageConnectionEnvelopeBase<OracleConnection>>? _connect;

        public int DestroyCount { get; private set; }
        public int DisposeCount { get; private set; }

        public Task<StorageConnectionEnvelopeBase<OracleConnection>> ConnectAsync(CancellationToken? cancellationToken = null)
        {
            _connect = new TaskCompletionSource<StorageConnectionEnvelopeBase<OracleConnection>>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            return _connect.Task;
        }

        public Task ReleaseAsync(StorageConnectionEnvelopeBase<OracleConnection> connection,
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

        public StorageConnectionEnvelopeBase<OracleConnection> CompleteConnect()
        {
            var envelope = new OracleConnectionEnvelope(new OracleConnection(), DataStorageInstanceType.Writer);
            _connect!.SetResult(envelope);
            return envelope;
        }
    }
}
