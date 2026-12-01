using Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;

namespace Anarchy.Toolkit.Infrastructure.Caching.Service;

/// <summary>
/// Typed access to the snapshot of <typeparamref name="T"/> shared between a writer and its readers.
/// </summary>
/// <typeparam name="T">The cached value's type.</typeparam>
public interface ISnapshotCache<T>
{
    /// <summary>
    /// Reads the snapshot. Read-only: a miss returns <see langword="null"/>, stores nothing and runs no factory.
    /// </summary>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>The snapshot, or <see langword="null"/> when none is stored.</returns>
    ValueTask<CacheSnapshot<T>?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores <paramref name="value"/> as the current snapshot, refreshed now, in both the local and shared layers.
    /// </summary>
    /// <param name="value">The value to store.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>The stored snapshot.</returns>
    ValueTask<CacheSnapshot<T>> SetAsync(T value, CancellationToken cancellationToken = default);
}
