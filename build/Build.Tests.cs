using Anarchy.Toolkit.Automation.Build.Component;
using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using Anarchy.Toolkit.Automation.Build.Extensions.Common;
using Fallout.Common;

namespace Anarchy.Toolkit.Build;

internal sealed partial class Build
{
    /// <summary>Runs the Testing showcase separately from the unit tests used by package publishing.</summary>
    public Target TestSamples => d => d
        .Description("Runs the sample testing showcase")
        .DependsOn(this.As<IStandardBuild>().Compile)
        .Executes(() => {
            var standard = this.As<IStandardBuild>();
            standard.RunTests(
                [
                    RootDirectory / "samples" / "Samples.Testing" /
                  "Samples.Testing.csproj"
                ],
                noBuild: standard.IsBuilt);
        });

    /// <summary>Includes the sample showcase in the repository's full test run.</summary>
    Target IStandardBuild.TestAll => d => d
        .Description("Runs all solution tests, including the sample testing showcase")
        .DependsOn(
            this.As<IStandardBuild>().TestUnit,
            this.As<IStandardBuild>().TestIntegration,
            this.As<IStandardBuild>().TestEndToEnd,
            TestSamples);
}
