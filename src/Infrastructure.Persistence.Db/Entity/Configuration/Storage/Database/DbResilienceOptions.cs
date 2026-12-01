namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Configuration.Storage.Database;

/// <summary>
///     Options that configure the database resilience (retry) pipeline.
/// </summary>
/// <param name="RetryCount">Maximum number of retry attempts for transient failures.</param>
/// <remarks>
///     Consumed by <see cref="Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database.DbAsyncRetryPolicyBuilder{TDbConnection, TDialect}" />,
///     which retries the exceptions the dialect classifies as transient (plus <see cref="AdditionalTransientErrors" />)
///     with an exponential back-off: the delay before retry attempt <c>n</c> (zero-based) is
///     <c><see cref="BackoffBase" /> * 2^n</c>, capped at <see cref="MaximumBackoff" />. The defaults reproduce
///     <c>2^(n + 1)</c> seconds (2s, 4s, 8s, ...) without a cap or jitter.
/// </remarks>
public record DbResilienceOptions(int RetryCount)
{
    /// <summary>Default <see cref="BackoffBase" />: 2 seconds.</summary>
    public static readonly TimeSpan DefaultBackoffBase = TimeSpan.FromSeconds(2);

    /// <summary>Delay before the first retry; doubled for every following attempt. Defaults to 2 seconds.</summary>
    public TimeSpan BackoffBase { get; init; } = DefaultBackoffBase;

    /// <summary>Upper bound of a single retry delay, or <see langword="null" /> (the default) for no bound.</summary>
    public TimeSpan? MaximumBackoff { get; init; }

    /// <summary>
    ///     Whether every delay is multiplied by a random factor between 0.5 and 1.5 (before the cap), so concurrent
    ///     callers do not retry in lockstep. Defaults to <see langword="false" />.
    /// </summary>
    public bool UseJitter { get; init; }

    /// <summary>
    ///     Extra predicates classifying an exception as transient, on top of the provider dialect. Empty by default.
    /// </summary>
    public IReadOnlyList<Func<Exception, bool>> AdditionalTransientErrors { get; init; } = [];
}
