using Anarchy.Toolkit.Core.Telemetry.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;

namespace Anarchy.Toolkit.Core.Telemetry;

/// <summary>
/// The toolkit's telemetry conventions on top of the <see cref="ICoreTelemetry"/> primitives: call-site attribution,
/// standard metric names, timers, monitored actions and log helpers.
/// </summary>
/// <remarks>
/// <para>Toolkit packages and applications depend on this class; it is registered by
/// <see cref="TelemetryServiceCollectionExtensions.AddCoreTelemetry"/>. To change where logs and metrics go, replace
/// <see cref="ICoreTelemetry"/>, <see cref="IMetricRecorder"/> or the logging providers, not this class.</para>
/// <para>Notable occurrences are logged with a stable <see cref="EventId"/>
/// (<see cref="Log(LogLevel, CallSite, EventId, Exception?, string, object?[])"/>) and, where the count matters,
/// counted with <see cref="IncrementCounter(CallSite, string, long, KeyValuePair{string, object?}[])"/>. Routing them
/// to a vendor's event API is a logging provider's or recorder's job.</para>
/// <para>Recording a metric never throws: a failure of the <see cref="IMetricRecorder"/> is logged as a warning.
/// Calls made directly on <see cref="Metrics"/> are not protected.</para>
/// <para>Nothing is disposed here: the primitives belong to whoever created them.</para>
/// </remarks>
/// <param name="core">The logger and metric recorder.</param>
/// <example>
/// <code language="csharp">
/// public sealed class OrderService(AppTelemetry telemetry)
/// {
///     public Task&lt;Order&gt; LoadAsync(int id, CancellationToken token) =>
///         telemetry.MonitoredActionAsync(this.CalledFrom(), () => repository.GetAsync(id, token), token);
/// }
/// </code>
/// </example>
[SuppressMessage("Usage", "CA2254:Template should be a static expression",
    Justification = "Templates are supplied by the callers and prefixed with the call site.")]
public sealed partial class AppTelemetry(ICoreTelemetry core)
{
    /// <summary>Discards every log and metric, for tests and tools that do not observe telemetry.</summary>
    public static AppTelemetry Null { get; } = new(CoreTelemetry.Null);

    /// <summary>The primitives this instance builds on.</summary>
    public ICoreTelemetry Core { get; } = core ?? throw new ArgumentNullException(nameof(core));

    /// <summary>The logger.</summary>
    public ILogger Logger => Core.Logger;

    /// <summary>The metric recorder.</summary>
    public IMetricRecorder Metrics => Core.Metrics;

    /// <summary>Opens structured log scopes on <see cref="Logger"/>.</summary>
    public LogContext LogContext => field ??= new LogContext(Core.Logger);

    /// <summary>
    /// Creates the telemetry from existing logging and metrics infrastructure, without dependency injection (for
    /// console tools and tests).
    /// </summary>
    /// <param name="loggerFactory">Creates the logger; owned by the caller.</param>
    /// <param name="meterFactory">Creates and owns the meter; metrics are discarded when <see langword="null"/>.</param>
    /// <returns>The telemetry.</returns>
    public static AppTelemetry Create(ILoggerFactory loggerFactory, IMeterFactory? meterFactory = null) =>
        new(CoreTelemetry.Create(loggerFactory, meterFactory));

    /// <summary>Returns the standard metric name <c>{class_name}.{method_name}.{suffix}</c>.</summary>
    /// <param name="callSite">The operation's call site.</param>
    /// <param name="suffix">The suffix, usually one of <see cref="MetricSuffixes"/>.</param>
    /// <returns>The metric name.</returns>
    public static string MetricName(CallSite callSite, string suffix) => $"{callSite.ToMetricPrefix()}.{suffix}";
}
