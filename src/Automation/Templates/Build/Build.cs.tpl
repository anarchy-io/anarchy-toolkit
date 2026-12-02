using Anarchy.Toolkit.Automation.Build.Component;
using Anarchy.Toolkit.Automation.Build.Core.Entity.Build;
using Anarchy.Toolkit.Automation.Build.Extensions.Common;
using Anarchy.Toolkit.Automation.Build.Infrastructure.Telemetry;{{Usings}}

namespace {{Namespace}};

[BuildTelemetry]
internal class Build : {{BaseType}}, INuGetBuild, ILayeringBuild, IDependencyMapBuild,
                       IDependencyUpgradeBuild, IGitHooksBuild, IBoilerplateBuild, IDockerBuild,
                       IAgentSkillsBuild, IBuildTelemetry{{Interfaces}}
{
    public IReadOnlyCollection<Artifact> Artifacts => [];
    public static int Main() => Execute<Build>(x => x.As<IDefaultBuild>().Clean);
}
