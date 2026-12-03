using {{Namespace}}.Composition;
using Anarchy.Toolkit.Runtime.Host;
using Microsoft.Extensions.Hosting;
{{Usings}}
namespace {{Namespace}};

/// <summary>Runs the Toolkit worker host for this job.</summary>
/// <remarks>
/// Startup composes the services resolved by the worker. If you add Toolkit consumers outside the generated module,
/// ensure their dependencies (including ICoreTelemetry or singleton IAppSettings, when needed) are registered there.
/// Override ConfigureHostBuilder or ConfigureAppConfiguration on EntryPointWorker for host-specific setup.
/// </remarks>
public static class EntryPoint
{
    public static async Task Main(string[] args)
    {
        await using var worker = new EntryPointWorker();
        await worker.App.RunAsync();
    }
}

{{Worker}}
