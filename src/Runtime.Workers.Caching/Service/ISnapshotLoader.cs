namespace Anarchy.Toolkit.Runtime.Workers.Caching.Service;

/// <summary>
/// Loads the current value of the snapshot of <typeparamref name="T"/> from its source of truth (a database, an
/// API), for the snapshot refresher to store.
/// </summary>
/// <remarks>Resolved from a new scope for every load, so it may depend on scoped services.</remarks>
/// <typeparam name="T">The snapshot's type.</typeparam>
public interface ISnapshotLoader<T>
{
    /// <summary>Loads the value.</summary>
    /// <param name="cancellationToken">Cancelled when the load times out or the host stops.</param>
    /// <returns>The value to store as the new snapshot.</returns>
    Task<T> LoadAsync(CancellationToken? cancellationToken = null);
}
