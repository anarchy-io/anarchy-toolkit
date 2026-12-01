namespace Anarchy.Toolkit.Infrastructure.Caching.Health.Exceptions;

/// <summary>
/// No snapshot is stored under the key.
/// </summary>
/// <param name="key">The cache key.</param>
public class SnapshotMissingException(string key)
    : Exception($"No snapshot is stored under '{key}'.");
