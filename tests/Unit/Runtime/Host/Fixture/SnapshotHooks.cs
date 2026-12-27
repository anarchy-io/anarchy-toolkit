using Anarchy.Toolkit.Core.Service.Host;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;

/// <summary>Captures the snapshot hooks an entry point registers and records the participant calls they cause.</summary>
internal sealed class SnapshotHooks : IProcessSnapshotParticipant
{
    private readonly List<(Func<ValueTask> Before, Func<ValueTask> After)> _registered = [];

    public int Registrations => _registered.Count;

    public List<string> Calls { get; } = [];

    public void Register(Func<ValueTask> before, Func<ValueTask> after) => _registered.Add((before, after));

    public ValueTask SnapshotAsync() => _registered.Single().Before();

    public ValueTask RestoreAsync() => _registered.Single().After();

    public Task BeforeSnapshotAsync()
    {
        Calls.Add("before");
        return Task.CompletedTask;
    }

    public Task AfterRestoreAsync()
    {
        Calls.Add("after");
        return Task.CompletedTask;
    }
}
