using Anarchy.Toolkit.Core.Service.Host;
using Anarchy.Toolkit.Core.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Anarchy.Toolkit.Runtime.Extensions.System;

/// <summary>Runs a host's <see cref="IProcessSnapshotParticipant"/>s, for hosts that support process snapshots.</summary>
public static class ProcessSnapshotServiceProviderExtensions
{
    /// <param name="services">The host's root services.</param>
    extension(IServiceProvider services)
    {
        /// <summary>
        /// Runs every participant's <see cref="IProcessSnapshotParticipant.BeforeSnapshotAsync"/> in ascending order.
        /// Failures are logged, never thrown.
        /// </summary>
        /// <returns>A task that completes when every participant has run.</returns>
        public Task RunBeforeSnapshotAsync() =>
            RunAsync(services, nameof(IProcessSnapshotParticipant.BeforeSnapshotAsync),
                participants => participants.OrderBy(entry => entry.Order),
                participant => participant.BeforeSnapshotAsync());

        /// <summary>
        /// Runs every participant's <see cref="IProcessSnapshotParticipant.AfterRestoreAsync"/> in descending order.
        /// Failures are logged, never thrown.
        /// </summary>
        /// <returns>A task that completes when every participant has run.</returns>
        public Task RunAfterRestoreAsync() =>
            RunAsync(services, nameof(IProcessSnapshotParticipant.AfterRestoreAsync),
                participants => participants.OrderByDescending(entry => entry.Order),
                participant => participant.AfterRestoreAsync());
    }

    private static async Task RunAsync(IServiceProvider services, string phase,
        Func<IEnumerable<(IProcessSnapshotParticipant Participant, int Order)>, IEnumerable<(IProcessSnapshotParticipant Participant, int Order)>> sort,
        Func<IProcessSnapshotParticipant, Task> run)
    {
        foreach (var (participant, _) in sort(Resolve(services, phase)))
        {
            try
            {
                await run(participant);
            }
            catch (Exception exception)
            {
                LogFailure(services, phase, exception, participant.GetType().Name);
            }
        }
    }

    private static List<(IProcessSnapshotParticipant Participant, int Order)> Resolve(IServiceProvider services, string phase)
    {
        var resolved = new List<(IProcessSnapshotParticipant Participant, int Order)>();
        foreach (var registration in services.GetServices<ProcessSnapshotParticipantRegistration>())
        {
            Try(registration.ParticipantType.Name, () => Add(registration.Resolve(services)));
        }

        IProcessSnapshotParticipant[] direct = [];
        Try(nameof(IProcessSnapshotParticipant), () => direct = services.GetServices<IProcessSnapshotParticipant>().ToArray());
        foreach (var participant in direct)
        {
            Try(participant.GetType().Name, () => Add(participant));
        }

        return resolved;

        void Add(IProcessSnapshotParticipant participant) => resolved.Add((participant, participant.Order));

        void Try(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                LogFailure(services, phase, exception, name);
            }
        }
    }

    private static void LogFailure(IServiceProvider services, string phase, Exception exception, string participant)
    {
        try
        {
            services.GetService<AppTelemetry>()?.Log(LogLevel.Error, new CallSite("ProcessSnapshot", phase), exception,
                "Process snapshot participant failed in {Phase}: {Participant}", phase, participant);
        }
        catch
        {
            // A failing logger must not stop the remaining participants.
        }
    }
}
