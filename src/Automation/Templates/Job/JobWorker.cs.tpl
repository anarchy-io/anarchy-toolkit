using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace {{Namespace}}.Core.Service;

public sealed class JobWorker(IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await using (var scope = scopes.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<JobService>().RunAsync("worker");
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
