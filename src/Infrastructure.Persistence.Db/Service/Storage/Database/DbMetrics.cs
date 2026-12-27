using Anarchy.Toolkit.Core.Telemetry;
using Polly;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;

/// <summary>Call sites and tags shared by the database metrics.</summary>
internal static class DbMetrics
{
    /// <summary>Highest value of the <c>attempt</c> tag, which also stands for every later attempt.</summary>
    public const int MaximumAttempt = 5;

    /// <summary>Call site of the retry counter, fixed so that every provider's builder feeds the same one.</summary>
    public static readonly CallSite RetryCallSite = new("DbAsyncRetryPolicyBuilder", "OnRetry");

    /// <summary>Carries the policy's pool key to the retry pipeline, which the reader and writer policies share.</summary>
    public static readonly ResiliencePropertyKey<string> PoolKeyProperty = new("Anarchy.Toolkit.Db.PoolKey");

    /// <summary>Appends the <c>pool</c> tag, unless there is no pool key.</summary>
    /// <param name="poolKey">The key of the pool or policy, if any.</param>
    /// <param name="tags">The other tags.</param>
    /// <returns>The tags to record.</returns>
    public static KeyValuePair<string, object?>[] WithPool(string? poolKey, params KeyValuePair<string, object?>[] tags)
    {
        return string.IsNullOrEmpty(poolKey) ? tags : [.. tags, new("pool", poolKey)];
    }
}
