using Anarchy.Toolkit.Automation.Build.Cli.Command;
using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Service;

public sealed class ToolVersionTest
{
    [Fact]
    public void Run_GivenVersionOption_PrintsTheVersionWithoutCommitAndSucceeds()
    {
        var output = new StringWriter();
        var prompter = new ScriptedPrompter();

        var exitCode = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, Directory.GetCurrentDirectory(), output)
            .Run(["--version"], interactive: false);

        exitCode.Should().Be(0);
        output.ToString().Trim().Should().Be(ToolVersion.Current);
        ToolVersion.Current.Should().NotContain("+").And.MatchRegex(@"^\d+\.\d+\.\d+");
    }

    [Fact]
    public void Parse_GivenVersionOption_ReturnsVersionMode() =>
        ToolCommandLine.Parse(["--version"]).Mode.Should().Be(ToolMode.Version);
}
