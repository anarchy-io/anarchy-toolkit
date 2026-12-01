using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Flushes the buffered metrics when the host stops (<c>FlushMetricsAsync</c>), so long-running hosts do not lose the
/// last metrics of a buffering recorder such as DogStatsD.
/// </summary>
/// <remarks>Registered once by <c>DiFactory.AddDefaults</c>; it does nothing when the recorder does not buffer.</remarks>
/// <param name="services">The host's services.</param>
public sealed class MetricsFlushOnShutdownService(IServiceProvider services) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => services.FlushMetricsAsync(cancellationToken);
}
