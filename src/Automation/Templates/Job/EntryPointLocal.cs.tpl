using {{Namespace}}.Composition;
using {{Namespace}}.Core.Service;
using Anarchy.Toolkit.Runtime.Host;
using Microsoft.Extensions.DependencyInjection;
{{Usings}}

namespace {{Namespace}};

/// <summary>Runs the job locally and resolves its service from a scoped Toolkit host.</summary>
/// <remarks>Register additional application and Toolkit dependencies in Startup; this entry point owns only the host and scope.</remarks>
public static class EntryPointLocal
{
    public static async Task Main(string[] args)
    {
        await using var job = new LocalJob();
        Console.WriteLine(await job.RunAsync(args.FirstOrDefault() ?? "local"));
    }
}

public sealed class LocalJob : JobEntryPointBase<{{Startup}}>
{
    public async Task<string> RunAsync(string input)
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<JobService>().RunAsync(input);
    }
{{Overrides}}}
