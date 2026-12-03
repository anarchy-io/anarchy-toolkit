using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Runtime.Workers.Service.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace {{Namespace}}.Core.Service;

public sealed class JobWorker(
    AppTelemetry telemetry,
    IServiceProvider serviceProvider,
    IServiceScopeFactory scopes,
    IHostApplicationLifetime hostLifetime)
    : MonitoredWorkerBase(telemetry, WorkerFailurePolicy.Rethrow, serviceProvider, hostLifetime,
        recurringIntervalInSeconds: 30, delayedIntervalInSeconds: 30)
{
    protected override async Task<bool> RunIterationAsync(CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        using var correlationScope = BeginCorrelationScope();
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<JobService>().RunAsync("worker", stoppingToken);
        return true;
    }
}
