using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Anarchy.Toolkit.Core.Telemetry;

[SuppressMessage("Usage", "CA2254:Template should be a static expression",
    Justification = "Templates are supplied by the callers and prefixed with the call site.")]
public sealed partial class AppTelemetry
{
    #region MonitoredActionAsync

    /// <summary>
    /// Runs an operation, recording <c>{prefix}.execution_time</c> and <c>{prefix}.execution_count</c> tagged with
    /// <c>success</c> (and <c>cancelled</c> on cancellation) and logging failures.
    /// </summary>
    /// <remarks>
    /// A cancellation through <paramref name="cancellationToken"/> is logged at information level; other exceptions at
    /// error level. Exceptions are always rethrown, also when logging them or recording the metrics fails. The token is not passed to <paramref name="action"/>.
    /// </remarks>
    /// <typeparam name="TResult">The operation's result.</typeparam>
    /// <param name="callSite">The call site naming the metrics and prefixing the logs.</param>
    /// <param name="action">The operation.</param>
    /// <param name="cancellationToken">Distinguishes a cancellation from a failure.</param>
    /// <returns>The operation's result.</returns>
    public async Task<TResult> MonitoredActionAsync<TResult>(CallSite callSite, Func<Task<TResult>> action,
                                                             CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        var started = Stopwatch.GetTimestamp();
        var success = false;
        var cancelled = false;
        try
        {
            var result = await action();
            success = true;
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancelled = true;
            TryLog(LogLevel.Information, callSite, null, "Service action cancelled");
            throw;
        }
        catch (Exception exception)
        {
            TryLog(LogLevel.Error, callSite, exception, "Service action failed");
            throw;
        }
        finally
        {
            KeyValuePair<string, object?>[] tags = cancelled
                ? [new("success", false), new("cancelled", true)]
                : [new("success", success)];
            RecordDuration(callSite, Stopwatch.GetElapsedTime(started), tags);
            IncrementCounter(callSite, MetricSuffixes.ExecutionCount, 1, tags);
        }
    }

    /// <inheritdoc cref="MonitoredActionAsync{TResult}(CallSite, Func{Task{TResult}}, CancellationToken)"/>
    public Task MonitoredActionAsync(CallSite callSite, Func<Task> action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        return MonitoredActionAsync(callSite, async () => {
            await action();
            return true;
        }, cancellationToken);
    }

    #endregion
}
