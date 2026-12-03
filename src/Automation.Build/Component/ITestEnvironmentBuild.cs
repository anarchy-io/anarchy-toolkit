using Anarchy.Toolkit.Automation.Core.Service.Container;
using Fallout.Common;

namespace Anarchy.Toolkit.Automation.Build.Component;

/// <summary>
/// Opts integration and end-to-end tests into starting the local Compose environment and waiting for the configured
/// <see cref="IDockerBuild.DockerWaitFor"/> containers. Unit tests do not use this component.
/// </summary>
/// <remarks>
/// The environment starts in the background before <see cref="IStandardBuild.Restore"/>, and the wait runs after
/// <see cref="IStandardBuild.Lint"/> and <see cref="IStandardBuild.TestUnit"/> when they are part of the run, so the
/// images pull while the solution compiles, lints and runs its unit tests.
/// </remarks>
public interface ITestEnvironmentBuild : IDockerBuild
{
    private static Task? s_start;

    /// <summary>
    /// Pulls the images and starts the local environment in the background (passing <see cref="IDockerBuild.DockerArgs"/>
    /// on) without waiting for it; <see cref="WaitForTestEnvironment"/> joins it.
    /// </summary>
    Target StartTestEnvironment => d => d
        .Description("Start the local environment in the background for integration and end-to-end tests")
        .TryBefore<IStandardBuild>(x => x.Restore)
        .TryBefore<ILayeringBuild>(x => x.CheckLayering)
        .Executes(() => { s_start = Containers.StartInBackground(LocalContainerTasks.SplitArguments(DockerArgs)); });

    /// <summary>
    /// Waits for <see cref="StartTestEnvironment"/> to finish, then for the <see cref="IDockerBuild.DockerWaitFor"/>
    /// containers.
    /// </summary>
    Target WaitForTestEnvironment => d => d
        .Description("Wait for the local environment, then for DockerWaitFor containers")
        .DependsOn(StartTestEnvironment)
        .TryAfter<IStandardBuild>(x => x.Lint, x => x.TestUnit)
        .Executes(() => {
            s_start?.GetAwaiter().GetResult();
            Containers.WaitFor(DockerWaitFor, DockerWaitForHealthy, DockerTimeout, DockerStartTimeout);
        });

    /// <summary>
    /// Waits for the local environment and runs Flyway migrations only if the build also implements
    /// <see cref="IFlywayBuild"/>. Leaves the environment running and does not remove volumes.
    /// </summary>
    Target PrepareTestEnvironment => d => d
        .Description("Prepare the local environment for integration and end-to-end tests")
        .DependsOn(WaitForTestEnvironment)
        .TryDependsOn<IFlywayBuild>(x => x.FlywayMigrate);
}
