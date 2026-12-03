using {{Namespace}}.Composition;
using {{Namespace}}.Core.Service;
using Anarchy.Toolkit.Runtime.Aws.Host;
using Microsoft.Extensions.DependencyInjection;
{{Usings}}
namespace {{Namespace}};

/// <summary>Scheduled Lambda handler: <c>{{Namespace}}::{{Namespace}}.EntryPointLambda::HandleAsync</c>.</summary>
/// <remarks>
/// The Toolkit Lambda base builds the job host using Startup. Register each service it resolves in the Startup
/// composition, including ICoreTelemetry or singleton IAppSettings when a Toolkit feature requires them.
/// </remarks>
public sealed class EntryPointLambda : LambdaJobEntryPointBase<{{Startup}}>
{
    public Task HandleAsync() =>
        InvokeAsync(services => services.GetRequiredService<JobService>().RunAsync("scheduled"));
{{Overrides}}}
