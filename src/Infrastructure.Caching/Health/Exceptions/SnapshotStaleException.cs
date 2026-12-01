namespace Anarchy.Toolkit.Infrastructure.Caching.Health.Exceptions;

/// <summary>
/// The snapshot is older than its maximum age.
/// </summary>
/// <param name="key">The cache key.</param>
/// <param name="age">The snapshot's age.</param>
/// <param name="maxAge">The maximum age.</param>
public class SnapshotStaleException(string key, TimeSpan age, TimeSpan maxAge)
    : Exception($"The snapshot under '{key}' is {age} old, past its maximum age of {maxAge}.");
