using Amazon.Lambda.Core;
using Anarchy.Toolkit.Bootstrap.Aws.Telemetry;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Extensions.System;
using Anarchy.Toolkit.Runtime.Host;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Anarchy.Toolkit.Runtime.Aws.Host;

/// <summary>
/// Base entry point for Jobs and event handlers hosted as AWS Lambda functions.
/// </summary>
/// <remarks>
/// <para>The package references <c>Amazon.Lambda.Core</c>, so handlers can take an <c>ILambdaContext</c>.
/// The host is built once per execution environment, as in <see cref="JobEntryPointBase{TJobStartup}"/>. Each handler
/// starts its invocation with <see cref="BeginInvocation"/>, which stores the invocation's X-Ray trace id in
/// <see cref="AmazonRequestContext"/> and opens a service scope, or runs it whole with <see cref="InvokeAsync"/>.</para>
/// <para>The heartbeat is opt-in: when the application registers it (<c>AddHeartbeat</c> in
/// <c>Anarchy.Toolkit.Runtime.Workers</c>, which sets the keyed <see cref="string"/>
/// <see cref="HeartbeatMetricSuffixKey"/>), <see cref="InvokeAsync"/> increments
/// <c>lambda_job_entry_point.invoke_async.{suffix}</c> once tagged <c>phase=start</c> and once tagged
/// <c>phase=end</c> (with <c>success</c>), also when the handler throws. There is no timer.</para>
/// <para><see cref="InvokeAsync"/> flushes buffered metrics after the <c>end</c> beat, so a buffering recorder
/// (DogStatsD) sends them before the execution environment is frozen.</para>
/// <para>With Lambda SnapStart, the registered <c>IProcessSnapshotParticipant</c>s run before the snapshot and after
/// each restore; a failing one is logged and does not stop the others.</para>
/// </remarks>
/// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
/// <example>
/// <code language="csharp">
/// public sealed class EntryPointLambda : LambdaJobEntryPointBase&lt;Startup&gt;
/// {
///     public Task HandleAsync(SQSEvent sqsEvent, ILambdaContext context) =>
///         InvokeAsync(services => services.GetRequiredService&lt;IOrderHandler&gt;().HandleAsync(sqsEvent));
/// }
/// </code>
/// </example>
public abstract class LambdaJobEntryPointBase<TJobStartup> : JobEntryPointBase<TJobStartup>
    where TJobStartup : class, IStartup
{
    /// <summary>
    /// The environment variable in which the Lambda runtime exposes the X-Ray trace id of the current invocation.
    /// </summary>
    public const string TraceIdEnvironmentVariable = "_X_AMZN_TRACE_ID";

    /// <summary>
    /// The service key of the heartbeat's metric suffix (a keyed <see cref="string"/>); the heartbeat is enabled when
    /// it is registered. Same value as <c>HeartbeatServiceCollectionExtensions.HeartbeatMetricSuffixKey</c>.
    /// </summary>
    public const string HeartbeatMetricSuffixKey = MetricSuffixes.HeartbeatServiceKey;

    private static readonly CallSite HeartbeatCallSite = new("LambdaJobEntryPoint", nameof(InvokeAsync));

    /// <summary>
    /// Builds the job host, registering <see cref="HostKind.LambdaJob"/> as <see cref="IAppHostContext"/>, and the
    /// snapshot hooks (<see cref="RegisterSnapshotHooks"/>).
    /// </summary>
    protected LambdaJobEntryPointBase() : base(HostKind.LambdaJob)
    {
        // ReSharper disable once VirtualMemberCallInConstructor
#pragma warning disable S1699 // The hooks must exist before the Lambda runtime starts; overrides are documented not to use derived state
        RegisterSnapshotHooks(
            () => new ValueTask(App.Services.RunBeforeSnapshotAsync()),
            () => new ValueTask(App.Services.RunAfterRestoreAsync()));
#pragma warning restore S1699
    }

    /// <summary>
    /// Registers the callbacks that run the application's <c>IProcessSnapshotParticipant</c>s around a Lambda SnapStart
    /// snapshot, with <see cref="SnapshotRestore"/> by default. Called once, from the constructor, so an override (for
    /// example in tests) must not rely on derived-class state.
    /// </summary>
    /// <param name="beforeSnapshot">Runs before the snapshot.</param>
    /// <param name="afterRestore">Runs after each restore.</param>
    protected virtual void RegisterSnapshotHooks(Func<ValueTask> beforeSnapshot, Func<ValueTask> afterRestore)
    {
        SnapshotRestore.RegisterBeforeSnapshot(beforeSnapshot);
        SnapshotRestore.RegisterAfterRestore(afterRestore);
    }

    /// <summary>
    /// The heartbeat's metric suffix, or <see langword="null"/> when the heartbeat is not enabled. Reads the keyed
    /// <see cref="string"/> <see cref="HeartbeatMetricSuffixKey"/>; override to enable it without registering it.
    /// </summary>
    protected virtual string? HeartbeatMetricSuffix => App.Services.GetKeyedService<string>(HeartbeatMetricSuffixKey);

    /// <summary>
    /// Starts an invocation: stores its X-Ray trace id (from <see cref="TraceIdEnvironmentVariable"/>) in
    /// <see cref="AmazonRequestContext"/> for the current async flow and creates a service scope for it.
    /// </summary>
    /// <returns>The invocation's service scope; dispose it when the invocation ends.</returns>
    protected AsyncServiceScope BeginInvocation()
    {
        AmazonRequestContext.SetValues(Environment.GetEnvironmentVariable(TraceIdEnvironmentVariable));
        return App.Services.CreateAsyncScope();
    }

    /// <summary>
    /// Runs one invocation in its own scope (see <see cref="BeginInvocation"/>), recording the heartbeat's
    /// <c>start</c> and <c>end</c> beats when it is enabled. An exception from <paramref name="handler"/> is rethrown
    /// unchanged after the <c>end</c> beat. Buffered metrics are flushed at the end of every invocation
    /// (<c>FlushMetricsAsync</c>: only when the recorder is an <see cref="IFlushableMetricRecorder"/>; a failed flush is
    /// logged, never thrown).
    /// </summary>
    /// <param name="handler">The invocation's work, given the scope's services.</param>
    /// <returns>A task that completes when the invocation ends.</returns>
    protected async Task InvokeAsync(Func<IServiceProvider, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var suffix = HeartbeatMetricSuffix;
        var telemetry = suffix is null ? null : App.Services.GetService<AppTelemetry>();
        Beat(telemetry, suffix, "start", null);

        var success = false;
        try
        {
            await using var scope = BeginInvocation();
            await handler(scope.ServiceProvider);
            success = true;
        }
        finally
        {
            Beat(telemetry, suffix, "end", success);
            await App.Services.FlushMetricsAsync();
        }
    }

    private static void Beat(AppTelemetry? telemetry, string? suffix, string phase, bool? success)
    {
        if (telemetry is null || suffix is null)
        {
            return;
        }

        try
        {
            KeyValuePair<string, object?>[] tags = success is null
                ? [new("phase", phase)]
                : [new("phase", phase), new("success", success.Value)];
            telemetry.IncrementCounter(HeartbeatCallSite, suffix, 1, tags);
        }
        catch (Exception exception)
        {
            // A beat must never fail the invocation nor hide its outcome.
            try
            {
                telemetry.Log(LogLevel.Warning, HeartbeatCallSite, exception, "The heartbeat's {Phase} beat failed", phase);
            }
            catch
            {
                // Telemetry is failing; the invocation's outcome still wins.
            }
        }
    }
}
