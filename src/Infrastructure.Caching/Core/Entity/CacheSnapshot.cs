namespace Anarchy.Toolkit.Infrastructure.Caching.Core.Entity;

/// <summary>
/// A cached value together with the time it was refreshed.
/// </summary>
/// <typeparam name="T">The cached value's type.</typeparam>
/// <param name="Value">The cached value.</param>
/// <param name="RefreshedAt">When the writer stored the value.</param>
public sealed record CacheSnapshot<T>(T Value, DateTimeOffset RefreshedAt);
