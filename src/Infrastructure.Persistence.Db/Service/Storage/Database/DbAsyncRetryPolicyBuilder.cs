using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Core.Service.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Configuration.Storage.Database;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using System.Data.Common;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;

/// <summary>
///     Builds an exponential back-off retry pipeline that retries the exceptions classified as transient by
///     <typeparamref name="TDialect" />.
/// </summary>
/// <typeparam name="TDbConnection">The type of database connection the pipeline is used with.</typeparam>
/// <typeparam name="TDialect">The provider dialect classifying transient exceptions.</typeparam>
/// <param name="options">
///     Resilience options: maximum retries, back-off base, maximum and jitter, and extra transient errors.
/// </param>
/// <param name="telemetry">Application telemetry used to log a warning on every retry and to count retries.</param>
/// <remarks>
///     The delay before retry attempt <c>n</c> (zero-based) is computed by <see cref="RetryDelay" />; with the default
///     options it is <c>2^(n + 1)</c> seconds, i.e. 2s, 4s, 8s, ...
///     The pipeline is consumed by <see cref="ResilienceDbPolicy{TDbConnection}" />.
///     Every retry increments <c>db_async_retry_policy_builder.on_retry.retry</c>, whatever the provider, tagged
///     <c>attempt</c> (1 to 5, where 5 also counts the later attempts) and <c>pool</c> when the policy has a key.
/// </remarks>
public class DbAsyncRetryPolicyBuilder<TDbConnection, TDialect>(DbResilienceOptions options, AppTelemetry? telemetry = null)
    : IAsyncRetryPolicyBuilder<TDbConnection>
    where TDbConnection : DbConnection
    where TDialect : IDbDialect
{
    /// <inheritdoc />
    public ResiliencePipeline Build()
    {
        var caller = this.CalledFrom();

        return new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = options.RetryCount,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(IsTransient),
                DelayGenerator = args => new ValueTask<TimeSpan?>(RetryDelay(options, args.AttemptNumber)),
                OnRetry = args => {
                    var exception = args.Outcome.Exception;
                    if (exception is not null)
                    {
                        telemetry?.Log(
                            LogLevel.Warning,
                            caller,
                            exception,
                            "Retry operation attempt {RetryCount} after {TimeSpan}s because {Exception}",
                            args.AttemptNumber + 1,
                            args.RetryDelay.TotalSeconds,
                            exception.Message
                        );
                    }

                    telemetry?.IncrementCounter(DbMetrics.RetryCallSite, MetricSuffixes.Retry, 1,
                        DbMetrics.WithPool(
                            args.Context.Properties.GetValue(DbMetrics.PoolKeyProperty, string.Empty),
                            new KeyValuePair<string, object?>("attempt",
                                Math.Min(args.AttemptNumber + 1, DbMetrics.MaximumAttempt))));

                    return default;
                }
            })
            .Build();
    }

    /// <summary>
    ///     Whether the exception is retried: the dialect's <see cref="IDbDialect.IsTransient" /> or any of
    ///     <see cref="DbResilienceOptions.AdditionalTransientErrors" />. Providers override it to add their own error lists.
    /// </summary>
    /// <param name="exception">The exception raised by the operation.</param>
    /// <returns><see langword="true" /> when the operation may be retried.</returns>
    protected virtual bool IsTransient(Exception exception) =>
        TDialect.IsTransient(exception) || options.AdditionalTransientErrors.Any(isTransient => isTransient(exception));

    /// <summary>Computes the delay before retry attempt <paramref name="attemptNumber" />.</summary>
    /// <param name="options">The resilience options.</param>
    /// <param name="attemptNumber">Zero-based retry attempt number.</param>
    /// <returns>
    ///     <c>BackoffBase * 2^attemptNumber</c>, multiplied by a random factor in [0.5, 1.5) when jitter is enabled, and
    ///     capped at <see cref="DbResilienceOptions.MaximumBackoff" /> when set.
    /// </returns>
    public static TimeSpan RetryDelay(DbResilienceOptions options, int attemptNumber)
    {
        var seconds = options.BackoffBase.TotalSeconds * Math.Pow(2, attemptNumber);

        if (options.UseJitter)
        {
            seconds *= 0.5 + Random.Shared.NextDouble();
        }

        if (options.MaximumBackoff is { } maximum && seconds > maximum.TotalSeconds)
        {
            return maximum;
        }

        return seconds >= TimeSpan.MaxValue.TotalSeconds ? TimeSpan.MaxValue : TimeSpan.FromSeconds(seconds);
    }
}
