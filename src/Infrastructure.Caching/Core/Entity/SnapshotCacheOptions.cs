namespace Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;

/// <summary>
/// The caching options of one snapshot type.
/// </summary>
/// <typeparam name="T">The cached value's type.</typeparam>
public sealed class SnapshotCacheOptions<T>
{
    /// <summary>
    /// The cache key. Defaults to <c>snapshot:</c> followed by the type's full name.
    /// </summary>
    public string Key { get; init; } = $"snapshot:{typeof(T).FullName}";

    /// <summary>
    /// How long the shared (distributed) layer keeps a snapshot. Defaults to one day.
    /// </summary>
    public TimeSpan Expiration { get; init; } = TimeSpan.FromDays(1);

    /// <summary>
    /// How long each process keeps a snapshot in memory before reading the shared layer again. Defaults to one minute.
    /// </summary>
    public TimeSpan LocalCacheExpiration { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How old a snapshot may be before the freshness health check fails. Defaults to one hour.
    /// </summary>
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromHours(1);
}
