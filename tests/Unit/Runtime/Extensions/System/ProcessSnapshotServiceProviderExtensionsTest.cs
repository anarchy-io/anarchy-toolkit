using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Service.Host;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Runtime.Extensions.System;
using Anarchy.Toolkit.Testing.Db.Fake;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Extensions.System;

public class ProcessSnapshotServiceProviderExtensionsTest
{
    [Fact]
    public async Task Run_OrdersAscendingBeforeAndDescendingAfter_AndContinuesPastFailures()
    {
        var calls = new List<string>();
        await using var services = new ServiceCollection()
            .AddSingleton<IProcessSnapshotParticipant>(new Participant("pool", IProcessSnapshotParticipant.ResourceOrder, calls))
            .AddSingleton<IProcessSnapshotParticipant>(new Participant("first", 0, calls))
            .AddSingleton<IProcessSnapshotParticipant>(new Participant("failing", 0, calls, fails: true))
            .AddSingleton<IProcessSnapshotParticipant>(new Participant("last", 0, calls))
            .BuildServiceProvider();

        await services.RunBeforeSnapshotAsync();
        calls.Should().Equal("before first", "before failing", "before last", "before pool");

        calls.Clear();
        await services.RunAfterRestoreAsync();
        calls.Should().Equal("after pool", "after first", "after failing", "after last");
    }

    [Fact]
    public async Task Run_SkipsOnlyTheParticipantsThatCannotBeCreatedOrOrdered()
    {
        var calls = new List<string>();
        using var telemetry = new TestTelemetry();
        await using var services = new ServiceCollection()
            .AddSingleton(telemetry.Telemetry)
            .AddProcessSnapshotParticipant<FailingConstructor>()
            .AddProcessSnapshotParticipant<Participant>(_ => throw new InvalidOperationException("factory"))
            .AddProcessSnapshotParticipant<FailingOrder>()
            .AddProcessSnapshotParticipant(_ => new HealthyParticipant(calls))
            .AddSingleton<IProcessSnapshotParticipant>(_ => throw new InvalidOperationException("direct"))
            .BuildServiceProvider();

        await services.RunBeforeSnapshotAsync();
        await services.RunAfterRestoreAsync();

        calls.Should().Equal("before", "after");
        telemetry.Logs.Where(log => log.Level == LogLevel.Error).Should().HaveCount(8, "four participants fail in each phase");
    }

    [Fact]
    public async Task AddProcessSnapshotParticipant_RegistersEachTypeOnceAsASingleton()
    {
        var created = 0;
        var calls = new List<string>();
        await using var services = new ServiceCollection()
            .AddProcessSnapshotParticipant(Create)
            .AddProcessSnapshotParticipant(Create)
            .BuildServiceProvider();

        await services.RunBeforeSnapshotAsync();
        await services.RunAfterRestoreAsync();

        created.Should().Be(1);
        calls.Should().Equal("before", "after");

        HealthyParticipant Create(IServiceProvider _)
        {
            created++;
            return new HealthyParticipant(calls);
        }
    }

    [Fact]
    public async Task ConnectionPools_AreClearedAfterTheWarmUpAndBeforeAnythingElseOnRestore()
    {
        var calls = new List<string>();
        var writer = Pool("writer");
        var reader = Pool("reader");
        await using var services = new ServiceCollection()
            .AddKeyedSingleton(DbServiceKeys.Writer, writer)
            .AddKeyedSingleton(DbServiceKeys.Reader, reader)
            .AddConnectionPoolSnapshotParticipant<RecordingDbConnection>()
            .AddConnectionPoolSnapshotParticipant<RecordingDbConnection>()
            .AddSingleton<IProcessSnapshotParticipant>(new Participant("application", 0, calls))
            .BuildServiceProvider();

        await services.RunBeforeSnapshotAsync();
        await services.RunAfterRestoreAsync();

        calls.Should().Equal("before application", "writer", "reader", "writer", "reader", "after application");

        IDbConnectionPool<RecordingDbConnection> Pool(string name)
        {
            var pool = new Mock<IDbConnectionPool<RecordingDbConnection>>();
            pool.Setup(p => p.DestroyAsync(It.IsAny<CancellationToken?>())).Callback(() => calls.Add(name)).Returns(Task.CompletedTask);
            return pool.Object;
        }
    }

    private sealed class HealthyParticipant(List<string> calls) : IProcessSnapshotParticipant
    {
        public Task BeforeSnapshotAsync()
        {
            calls.Add("before");
            return Task.CompletedTask;
        }

        public Task AfterRestoreAsync()
        {
            calls.Add("after");
            return Task.CompletedTask;
        }
    }

    private sealed class FailingConstructor : IProcessSnapshotParticipant
    {
        public FailingConstructor() => throw new InvalidOperationException("constructor");
    }

    private sealed class FailingOrder : IProcessSnapshotParticipant
    {
        public int Order => throw new InvalidOperationException("order");
    }

    private sealed class Participant(string name, int order, List<string> calls, bool fails = false) : IProcessSnapshotParticipant
    {
        public int Order => order;

        public Task BeforeSnapshotAsync() => Run("before");

        public Task AfterRestoreAsync() => Run("after");

        private Task Run(string phase)
        {
            calls.Add($"{phase} {name}");
            return fails ? Task.FromException(new InvalidOperationException(name)) : Task.CompletedTask;
        }
    }
}
