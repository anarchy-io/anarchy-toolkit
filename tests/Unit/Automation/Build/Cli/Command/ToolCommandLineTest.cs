using Anarchy.Toolkit.Automation.Build.Cli.Command;
using Anarchy.Toolkit.Automation.Core.Entity;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Command;

public class ToolCommandLineTest
{
    [Fact]
    public void Parse_ScaffoldTestsForProject_PreservesKindAndPath()
    {
        var command = ToolCommandLine.Parse([
            "scaffold", "tests", "integration", "--for", "src/Infrastructure.Persistence/Infrastructure.Persistence.csproj", "--dry-run"
        ]);

        command.Mode.Should().Be(ToolMode.Scaffold);
        command.ScaffoldTarget.Should().Be(ScaffoldTarget.Tests);
        command.TestKind.Should().Be("Integration");
        command.ForProject.Should().Be("src/Infrastructure.Persistence/Infrastructure.Persistence.csproj");
        command.DryRun.Should().BeTrue();
    }

    [Theory]
    [InlineData("scaffold tests unit --for")]
    [InlineData("scaffold tests unit --for src/A/A.csproj --for src/B/B.csproj")]
    [InlineData("scaffold api Orders --for src/A/A.csproj")]
    public void Parse_ForOptionWithoutOneTestTargetProject_IsInvalid(string args)
    {
        ToolCommandLine.Parse(args.Split(' ')).Mode.Should().Be(ToolMode.Invalid);
    }

    [Fact]
    public void ScaffoldUsage_ListsTheForOption()
    {
        ToolCommandLine.ScaffoldUsage.Should().Contain("--for <src-project.csproj>");
    }
}
