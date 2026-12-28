using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Core.Service.Host;

/// <summary>
/// A participant registered with <c>AddProcessSnapshotParticipant</c>, resolved on its own so that one that cannot be
/// created does not prevent the others from running.
/// </summary>
public abstract class ProcessSnapshotParticipantRegistration
{
    private protected ProcessSnapshotParticipantRegistration()
    {
    }

    /// <summary>The participant's type.</summary>
    public abstract Type ParticipantType { get; }

    /// <summary>Resolves the singleton participant.</summary>
    /// <param name="services">The host's root services.</param>
    /// <returns>The participant.</returns>
    public abstract IProcessSnapshotParticipant Resolve(IServiceProvider services);
}

/// <inheritdoc/>
/// <typeparam name="T">The participant type.</typeparam>
internal sealed class ProcessSnapshotParticipantRegistration<T> : ProcessSnapshotParticipantRegistration
    where T : class, IProcessSnapshotParticipant
{
    public static readonly object Key = typeof(ProcessSnapshotParticipantRegistration);

    public override Type ParticipantType => typeof(T);

    public override IProcessSnapshotParticipant Resolve(IServiceProvider services) => services.GetRequiredKeyedService<T>(Key);
}
