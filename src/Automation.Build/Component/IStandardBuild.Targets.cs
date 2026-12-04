using Anarchy.Toolkit.Automation.Core.Service;
using Fallout.Common;
using Fallout.Common.Tools.DotNet;
using Fallout.Common.Utilities;
using static Fallout.Common.Tools.DotNet.DotNetTasks;

namespace Anarchy.Toolkit.Automation.Build.Component;

public partial interface IStandardBuild
{
    /// <summary>
    /// Restores the NuGet packages of the solution.
    /// </summary>
    Target Restore => d => d
        .Description("Installs NuGet packages")
        .Executes(() => DotNetRestore(s => s
            .SetProjectFile(Solution)
            .SetVerbosity(ToolVerbosity)));

    /// <summary>
    /// Builds the solution in <see cref="IDefaultBuild.Configuration"/>, after <see cref="Restore"/>, honouring
    /// <see cref="IDefaultBuild.TreatWarningsAsErrors"/>.
    /// </summary>
    Target Compile => d => d
        .Description("Compiles the full solution")
        .DependsOn(Restore)
        .Executes(() => DotNetBuild(s => s
            .SetProjectFile(Solution)
            .SetConfiguration(Configuration)
            .SetNoRestore(IsRestored)
            .SetVerbosity(ToolVerbosity)
            .SetTreatWarningsAsErrors(TreatWarningsAsErrors)));

    /// <summary>
    /// Runs the <c>Unit</c> test projects (see <see cref="IsTestProjectOfKind"/>) after <see cref="Compile"/>.
    /// </summary>
    Target TestUnit => d => d
        .Description("Runs test projects: Unit")
        .DependsOn(Compile)
        .Executes(() => RunTestsOfKind(TestKind.Unit));

    /// <summary>
    /// Runs the <c>Integration</c> test projects after compilation and any opted-in local environment preparation.
    /// </summary>
    Target TestIntegration => d => d
        .Description("Runs test projects: Integration")
        .DependsOn(Compile)
        .TryDependsOn<ITestEnvironmentBuild>(x => x.PrepareTestEnvironment)
        .Executes(() => RunTestsOfKind(TestKind.Integration));

    /// <summary>
    /// Runs the <c>EndToEnd</c> test projects after compilation and any opted-in local environment preparation, and after
    /// <see cref="TestIntegration"/> when both are part of the run.
    /// </summary>
    Target TestEndToEnd => d => d
        .Description("Runs test projects: EndToEnd")
        .DependsOn(Compile)
        .After(TestIntegration)
        .TryDependsOn<ITestEnvironmentBuild>(x => x.PrepareTestEnvironment)
        .Executes(() => RunTestsOfKind(TestKind.EndToEnd));

    /// <summary>
    /// Runs the <c>Integration</c> and <c>EndToEnd</c> test projects in parallel after compilation and any opted-in
    /// local environment preparation. Opt-in: the suites must not share state in the environment, and their output
    /// interleaves. <see cref="TestAll"/> and <see cref="PullRequest"/> run them one after the other instead.
    /// </summary>
    Target TestIntegrationAndEndToEnd => d => d
        .Description("Runs test projects: Integration and EndToEnd, in parallel")
        .DependsOn(Compile)
        .TryDependsOn<ITestEnvironmentBuild>(x => x.PrepareTestEnvironment)
        .Executes(() => Parallel.Invoke(
            () => RunTestsOfKind(TestKind.Integration),
            () => RunTestsOfKind(TestKind.EndToEnd)));

    /// <summary>
    /// Runs <see cref="TestUnit"/>, <see cref="TestIntegration"/> and <see cref="TestEndToEnd"/>, in that order.
    /// </summary>
    Target TestAll => d => d
        .Description("Runs all solution tests")
        .DependsOn(TestUnit, TestIntegration, TestEndToEnd);

    /// <summary>
    /// Verifies with <c>dotnet format --verify-no-changes</c> that the solution, and the build host
    /// (<c>build/_build.csproj</c>, which solution builds exclude), need no formatting or analyzer fixes of warning
    /// severity or above, failing otherwise.
    /// </summary>
    Target Lint => d => d
        .Description("Runs linter analysis on the whole solution")
        .DependsOn(Restore)
        .Executes(() => Format(" --verify-no-changes"));

    /// <summary>
    /// Applies <c>dotnet format</c> fixes of warning severity or above to the solution and the build host, re-staging them when
    /// <see cref="AutoStageLintFixes"/> is set.
    /// </summary>
    Target LintFix => d => d
        .Description("Runs the linter auto-fixer on the whole solution")
        .DependsOn(Restore)
        .Executes(() => LintStagingTasks.Run(RootDirectory, AutoStageLintFixes, () => Format("")));

    /// <summary>
    /// Validates a pull request: lints, checks the layering (when the build implements
    /// <see cref="ILayeringBuild"/>) and runs every kind of test.
    /// </summary>
    Target PullRequest => d => d
        .Description("Runs all tests and validations for the Pull Request CI-pipeline")
        .DependsOn(Lint)
        .TryDependsOn<ILayeringBuild>(x => x.CheckLayering)
        .DependsOn(TestAll);

    /// <summary>
    /// Runs <c>dotnet format</c> on the solution, then on <c>build/_build.csproj</c> when it exists: the solution
    /// workspace only loads the projects its configuration builds, and solution builds exclude the build host.
    /// </summary>
    /// <param name="options">Extra options, each with a leading space.</param>
    private void Format(string options)
    {
        DotNet("format " + LintFlags() + options, RootDirectory);
        if (File.Exists(RootDirectory / "build" / "_build.csproj"))
        {
            DotNet("format build/_build.csproj " + LintFlags() + options, RootDirectory);
        }
    }

    /// <summary>
    /// The <c>dotnet format</c> options shared by <see cref="Lint"/> and <see cref="LintFix"/>.
    /// </summary>
    /// <returns>The options, space-separated.</returns>
    string LintFlags()
    {
        var result = new List<string> { "--severity", "warn", "--verbosity", ToolVerbosity.ToString() };
        if (IsRestored)
        {
            result.Add("--no-restore");
        }

        return result.Join(" ");
    }
}
