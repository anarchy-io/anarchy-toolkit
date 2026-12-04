using Anarchy.Toolkit.Core.Exceptions;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Microsoft.Extensions.Hosting;
using Polly;
using Polly.Retry;

namespace Anarchy.Toolkit.Runtime.Workers.Service.Worker;

/// <summary>
/// <see cref="MonitoredWorkerBase"/> that retries failed work with a configurable per-attempt timeout.
/// </summary>
/// <remarks>
/// <para>Each iteration calls <see cref="PerformWorkAsync"/> through a Polly pipeline that retries any exception except
/// <see cref="OperationCanceledException"/>, by default without limit, waiting <c>recurringInterval × attempt²</c> seconds
/// (by default capped at 120 seconds) between attempts. Every retry is recorded with
/// <see cref="MonitoredWorkerBase.RecordFailureAction"/>.</para>
/// <para>The legacy constructor sets a 120-second attempt timeout by default. With <see cref="ResilientWorkerOptions"/>,
/// the timeout defaults to off. A timeout cancels the work token and, when the work cooperates with cancellation,
/// surfaces as an <see cref="OperationTimeoutException"/>, which follows the retry policy. Host shutdown takes precedence.</para>
/// <para>A polling iteration has no inbound ids, so each iteration gets a new correlation id and each attempt a new
/// attempt id (see <see cref="MonitoredWorkerBase.BeginCorrelationScope"/>); logs written by the work carry both, and
/// the retry logs written between attempts carry the correlation id. Work that receives its own ids (for example from a message) opens a nested
/// <see cref="MonitoredWorkerBase.BeginCorrelationScope"/> with them.</para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// public sealed class OrderSyncWorker(AppTelemetry telemetry, IOrderSync sync) : ResilientWorkerBase(telemetry)
/// {
///     protected override async Task&lt;bool&gt; PerformWorkAsync(CancellationToken token) =>
///         await sync.SyncNextBatchAsync(token) &gt; 0;
/// }
/// </code>
/// </example>
public abstract class ResilientWorkerBase : MonitoredWorkerBase
{
    private ResiliencePipeline? _policy;
    private readonly TimeSpan? _performWorkTimeout;
    private readonly int _maxRetryAttempts;
    private readonly TimeSpan _maxRetryDelay;

    /// <summary>Creates a worker with the legacy retry and 120-second attempt timeout defaults.</summary>
    /// <param name="telemetry">Application telemetry.</param>
    /// <param name="recurringIntervalInSeconds">Delay after work and retry back-off base.</param>
    /// <param name="delayedIntervalInSeconds">Delay after an idle iteration.</param>
    /// <param name="performWorkTimeoutInSeconds">Timeout of a single attempt.</param>
    /// <param name="correlationIdOptions">Names the correlation log properties.</param>
    public ResilientWorkerBase(AppTelemetry telemetry, double recurringIntervalInSeconds = 2,
        double delayedIntervalInSeconds = 20, double performWorkTimeoutInSeconds = 120,
        CorrelationIdOptions? correlationIdOptions = null)
        : base(telemetry, recurringIntervalInSeconds, delayedIntervalInSeconds, correlationIdOptions)
    {
        _performWorkTimeout = TimeSpan.FromSeconds(performWorkTimeoutInSeconds);
        _maxRetryAttempts = int.MaxValue;
        _maxRetryDelay = TimeSpan.FromSeconds(120);
    }

    /// <summary>Creates a worker and resolves correlation property names from the service provider.</summary>
    /// <param name="telemetry">Application telemetry.</param>
    /// <param name="serviceProvider">Service provider used to resolve <see cref="CorrelationIdOptions"/>.</param>
    /// <param name="recurringIntervalInSeconds">Delay after work and retry back-off base.</param>
    /// <param name="delayedIntervalInSeconds">Delay after an idle iteration.</param>
    /// <param name="performWorkTimeoutInSeconds">Timeout of a single attempt.</param>
    /// <param name="correlationIdOptions">Explicit options; when omitted, resolve them from <paramref name="serviceProvider"/>.</param>
    public ResilientWorkerBase(AppTelemetry telemetry, IServiceProvider serviceProvider,
        double recurringIntervalInSeconds = 2, double delayedIntervalInSeconds = 20,
        double performWorkTimeoutInSeconds = 120, CorrelationIdOptions? correlationIdOptions = null)
        : base(telemetry, recurringIntervalInSeconds, delayedIntervalInSeconds,
            correlationIdOptions ?? ResolveCorrelationIdOptions(serviceProvider))
    {
        _performWorkTimeout = TimeSpan.FromSeconds(performWorkTimeoutInSeconds);
        _maxRetryAttempts = int.MaxValue;
        _maxRetryDelay = TimeSpan.FromSeconds(120);
    }

    /// <summary>Creates a worker with explicit retry and failure options.</summary>
    /// <param name="telemetry">Application telemetry.</param>
    /// <param name="options">Retry, timeout and failure policy options.</param>
    /// <param name="hostLifetime">Host lifetime, required for the stop-host failure policy.</param>
    /// <param name="recurringIntervalInSeconds">Delay after work and retry back-off base.</param>
    /// <param name="delayedIntervalInSeconds">Delay after an idle iteration.</param>
    /// <param name="correlationIdOptions">Names the correlation log properties.</param>
    public ResilientWorkerBase(AppTelemetry telemetry, ResilientWorkerOptions options,
        IHostApplicationLifetime? hostLifetime = null, double recurringIntervalInSeconds = 2,
        double delayedIntervalInSeconds = 20, CorrelationIdOptions? correlationIdOptions = null)
        : base(telemetry, (options ?? throw new ArgumentNullException(nameof(options))).FailurePolicy, hostLifetime,
            recurringIntervalInSeconds, delayedIntervalInSeconds, correlationIdOptions)
    {
        var maximumTimerDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
        if (options.MaxRetryAttempts < 0)
        {
            throw new OutOfRangeArgumentException(nameof(options.MaxRetryAttempts), options.MaxRetryAttempts, "Retry count must be non-negative.");
        }

        if (options.MaxRetryDelay < TimeSpan.Zero || options.MaxRetryDelay > maximumTimerDelay)
        {
            throw new OutOfRangeArgumentException(nameof(options.MaxRetryDelay), options.MaxRetryDelay, "Retry delay must be non-negative and fit a timer.");
        }

        if (options.AttemptTimeout is { } timeout && (timeout <= TimeSpan.Zero || timeout > maximumTimerDelay))
        {
            throw new OutOfRangeArgumentException(nameof(options.AttemptTimeout), timeout, "Attempt timeout must be positive and fit a timer.");
        }

        _performWorkTimeout = options.AttemptTimeout;
        _maxRetryAttempts = options.MaxRetryAttempts;
        _maxRetryDelay = options.MaxRetryDelay;
    }

    /// <summary>Creates a worker with explicit retry and failure options and resolves correlation property names from the service provider.</summary>
    public ResilientWorkerBase(AppTelemetry telemetry, ResilientWorkerOptions options,
        IServiceProvider serviceProvider, IHostApplicationLifetime? hostLifetime = null,
        double recurringIntervalInSeconds = 2, double delayedIntervalInSeconds = 20,
        CorrelationIdOptions? correlationIdOptions = null)
        : this(telemetry, options, hostLifetime, recurringIntervalInSeconds, delayedIntervalInSeconds,
            correlationIdOptions ?? ResolveCorrelationIdOptions(serviceProvider))
    {
    }

    /// <summary>
    /// Performs one unit of work. Throw to have the attempt retried.
    /// </summary>
    /// <param name="token">Cancelled when the host stops or the attempt times out.</param>
    /// <returns>
    /// <see langword="true"/> if work was done; <see langword="false"/> when idle (the next iteration is delayed
    /// longer).
    /// </returns>
    protected abstract Task<bool> PerformWorkAsync(CancellationToken token);

    /// <inheritdoc />
    protected sealed override async Task<bool> RunIterationAsync(CancellationToken stoppingToken)
    {
        var caller = this.CalledFrom();
        var correlationId = CreateCorrelationId();

        if (_policy is null)
        {
            var builder = new ResiliencePipelineBuilder();
            if (_maxRetryAttempts > 0)
            {
                builder.AddRetry(new RetryStrategyOptions
                {
                    MaxRetryAttempts = _maxRetryAttempts,
                    ShouldHandle = new PredicateBuilder().Handle<Exception>(ex => ex is not OperationCanceledException),
                    DelayGenerator = args => new ValueTask<TimeSpan?>(GetRetrySleepDuration(args.AttemptNumber + 1)),
                    OnRetry = args => {
                        var exception = args.Outcome.Exception;
                        if (exception is not null)
                        {
                            RecordFailureAction(caller, exception, args.AttemptNumber + 1, args.RetryDelay);
                        }

                        return default;
                    }
                });
            }

            _policy = builder.Build();
        }

        // Between attempts (where the retry is logged) only the correlation id is set.
        using var iterationScope = CorrelationContext.BeginScope(Telemetry.Logger, correlationId, attemptId: null,
            CorrelationIdOptions.CorrelationIdPropertyName, CorrelationIdOptions.AttemptIdPropertyName);

        return await _policy.ExecuteAsync(async policyToken => {
            stoppingToken.ThrowIfCancellationRequested();
            using var attemptScope = BeginCorrelationScope(correlationId);
            using var timeoutCts = _performWorkTimeout is { } timeout ? new CancellationTokenSource(timeout) : null;
            using var workCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, policyToken,
                timeoutCts?.Token ?? CancellationToken.None);

            try
            {
                return await PerformWorkAsync(workCts.Token);
            }
            catch (OperationCanceledException exception) when (!stoppingToken.IsCancellationRequested && timeoutCts?.IsCancellationRequested == true)
            {
                throw new OperationTimeoutException(_performWorkTimeout!.Value, exception);
            }
        }, stoppingToken);
    }

    private TimeSpan GetRetrySleepDuration(int retryCount)
    {
        var quadraticDelayInSeconds = IntervalRecurring.TotalSeconds * Math.Pow(retryCount, 2);
        return TimeSpan.FromSeconds(Math.Min(quadraticDelayInSeconds, _maxRetryDelay.TotalSeconds));
    }
}
