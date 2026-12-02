using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;

namespace {{Namespace}}.Core.Service;

public sealed class JobService(AppTelemetry telemetry)
{
    public Task<string> RunAsync(string input) =>
        telemetry.MonitoredActionAsync(this.CalledFrom(), () => {
            telemetry.LogInformation(this.CalledFrom(), "Processing {Input}", input);
            return Task.FromResult($"Processed {input}");
        });
}
