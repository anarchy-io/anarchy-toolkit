using Anarchy.Toolkit.Core.Service.Host;
using System.Collections.Concurrent;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

/// <summary>
/// Remembers which controller actions have already received a request, so the first one can be told apart as a cold
/// start.
/// </summary>
/// <remarks>
/// Thread-safe: of several concurrent first requests to an action, exactly one is cold. At most
/// <paramref name="capacity"/> actions are remembered; once full, unknown actions are reported as warm, so memory
/// stays bounded and no action is reported cold twice. A restored process snapshot starts over.
/// </remarks>
/// <param name="capacity">The maximum number of actions remembered.</param>
internal sealed class ColdStartTracker(int capacity = ColdStartTracker.DefaultCapacity) : IProcessSnapshotParticipant
{
    /// <summary>The default maximum number of actions remembered.</summary>
    public const int DefaultCapacity = 1024;

    private readonly ConcurrentDictionary<(string Controller, string Action), bool> _seen = new();
    private readonly Lock _writeLock = new();

    /// <summary>Records a request to an action and tells whether it is the first one.</summary>
    /// <param name="controller">The controller name.</param>
    /// <param name="action">The action name.</param>
    /// <returns><see langword="true"/> for the first request only.</returns>
    public bool IsFirstRequest(string controller, string action)
    {
        var key = (controller, action);
        if (_seen.ContainsKey(key))
        {
            return false;
        }

        lock (_writeLock)
        {
            return _seen.Count < capacity && _seen.TryAdd(key, true);
        }
    }

    /// <inheritdoc/>
    public Task AfterRestoreAsync()
    {
        Reset();
        return Task.CompletedTask;
    }

    /// <summary>Forgets every action, so the next request to each one is cold again.</summary>
    public void Reset()
    {
        lock (_writeLock)
        {
            _seen.Clear();
        }
    }
}
