using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Service.Host;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;
using Anarchy.Toolkit.Runtime.Extensions.System;
using Anarchy.Toolkit.Testing.Db.Fake;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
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
    public async Task Run_WhenAParticipantCannotBeResolved_DoesNotThrow()
    {
        await using var services = new ServiceCollection()
            .AddProcessSnapshotParticipant<Participant>(_ => throw new InvalidOperationException("no configuration"))
            .BuildServiceProvider();

        var act = () => services.RunBeforeSnapshotAsync();

        await act.Should().NotThrowAsync();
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
