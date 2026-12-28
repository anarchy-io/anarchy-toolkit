namespace Anarchy.Toolkit.Core.Service.Host;

/// <summary>
/// Takes part in a process snapshot (such as AWS Lambda SnapStart): the process is initialized once, frozen, and later
/// restored any number of times, so connections, unique values and cached time do not survive as they were.
/// </summary>
/// <remarks>
/// <para>Register participants with <c>AddProcessSnapshotParticipant</c>. They are singletons, resolved from the root
/// provider by hosts that support snapshots; other hosts never call them. A participant that fails, or cannot be
/// created, is logged and does not stop the others. Registering this interface directly works too, but then one that
/// cannot be created skips every participant registered that way.</para>
/// <para>Before the snapshot they run in ascending <see cref="Order"/>, so warm-up runs before resources are released;
/// after a restore, in descending order, so resources are renewed before anything uses them. Equal orders run in
/// registration order both times, those registered directly last.</para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// public sealed class CatalogWarmUp(ICatalog catalog) : IProcessSnapshotParticipant
/// {
///     public Task BeforeSnapshotAsync() => catalog.LoadAsync();
/// }
///
/// services.AddProcessSnapshotParticipant&lt;CatalogWarmUp&gt;();
/// </code>
/// </example>
public interface IProcessSnapshotParticipant
{
    /// <summary>The order of participants that release resources, such as connection pools: last before the snapshot, first after a restore.</summary>
    const int ResourceOrder = int.MaxValue;

    /// <summary>The position among the participants; <c>0</c> by default.</summary>
    int Order => 0;

    /// <summary>Called before the process is frozen. Does nothing by default.</summary>
    /// <returns>A task that completes when the participant is ready for the snapshot.</returns>
    Task BeforeSnapshotAsync() => Task.CompletedTask;

    /// <summary>Called after the process is restored, before it serves anything. Does nothing by default.</summary>
    /// <returns>A task that completes when the participant is ready to serve.</returns>
    Task AfterRestoreAsync() => Task.CompletedTask;
}
