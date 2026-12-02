using {{Namespace}}.Composition;
using Anarchy.Toolkit.Runtime.Host;
using Microsoft.Extensions.Hosting;
{{Usings}}
namespace {{Namespace}};

public static class EntryPoint
{
    public static async Task Main(string[] args)
    {
        await using var worker = new EntryPointWorker();
        await worker.App.RunAsync();
    }
}

{{Worker}}
