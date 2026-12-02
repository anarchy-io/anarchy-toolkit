using {{Namespace}}.Composition;
using {{Namespace}}.Core.Service;
using Anarchy.Toolkit.Runtime.Aws.Host;
using Microsoft.Extensions.DependencyInjection;
{{Usings}}
namespace {{Namespace}};

/// <summary>Scheduled Lambda handler: <c>{{Namespace}}::{{Namespace}}.EntryPointLambda::HandleAsync</c>.</summary>
public sealed class EntryPointLambda : LambdaJobEntryPointBase<{{Startup}}>
{
    public Task HandleAsync() =>
        InvokeAsync(services => services.GetRequiredService<JobService>().RunAsync("scheduled"));
{{Overrides}}}
