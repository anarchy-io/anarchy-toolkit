using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;

namespace {{Namespace}}.Core.Service;

public sealed class JobService(AppTelemetry telemetry)
{
    public Task<string> RunAsync(string input, CancellationToken? cancellationToken = null)
    {
        var token = cancellationToken ?? CancellationToken.None;
        return telemetry.MonitoredActionAsync(this.CalledFrom(), () => {
            token.ThrowIfCancellationRequested();
            telemetry.LogInformation(this.CalledFrom(), "Processing {Input}", input);
            return Task.FromResult($"Processed {input}");
        }, token);
    }
}
