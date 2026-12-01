using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Exceptions;
using Anarchy.Toolkit.Core.Exceptions;
using System.Collections.Frozen;

namespace Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;

// Each instance owns one snapshot. AppEnvironments holds the process-wide default instance and one instance per
// attached host environment.
internal class AppEnvironmentPolicy
{
    private readonly Lock _lock = new();
    private FrozenSet<string>? _localEnvironments;
    private bool _read;

    public AppEnvironmentPolicy()
    {
    }

    public AppEnvironmentPolicy(FrozenSet<string> localEnvironments)
    {
        _localEnvironments = localEnvironments;
    }

    // Default policy: set once; a different set after configuration or the first read throws.
    public void Configure(AppEnvironmentOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var snapshot = CreateSnapshot(options);
        lock (_lock)
        {
            if (_localEnvironments is null)
            {
                Volatile.Write(ref _localEnvironments, snapshot);
            }
            else if (!_localEnvironments.SetEquals(snapshot))
            {
                throw new AppEnvironmentsAlreadyEvaluatedException();
            }
        }
    }

    // Attached policy: a different set replaces the snapshot until the first read, then throws.
    public void Attach(FrozenSet<string> snapshot)
    {
        lock (_lock)
        {
            if (_localEnvironments is null || !Volatile.Read(ref _read))
            {
                Volatile.Write(ref _localEnvironments, snapshot);
            }
            else if (!_localEnvironments.SetEquals(snapshot))
            {
                throw new AppEnvironmentsAlreadyEvaluatedException();
            }
        }
    }

    public bool IsLocal(string? environmentName)
    {
        var localEnvironments = Volatile.Read(ref _read) ? Volatile.Read(ref _localEnvironments)! : MarkRead();
        return environmentName is not null && localEnvironments.Contains(environmentName);
    }

    private FrozenSet<string> MarkRead()
    {
        lock (_lock)
        {
            if (_localEnvironments is null)
            {
                Volatile.Write(ref _localEnvironments, CreateSnapshot(new AppEnvironmentOptions()));
            }

            Volatile.Write(ref _read, true);
            return _localEnvironments;
        }
    }

    // Copies first so validation and freezing see the same names; Development is always local.
    public static FrozenSet<string> CreateSnapshot(AppEnvironmentOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var names = options.LocalEnvironments.ToArray();
        foreach (var name in names)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new EmptyArgumentException(nameof(options.LocalEnvironments));
            }
        }

        return names.Append(AppEnvironments.Development).ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    }
}
