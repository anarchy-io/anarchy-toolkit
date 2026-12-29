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

    [Theory]
    [InlineData("--lambda-api", "--response-streaming")]
    [InlineData("--response-streaming", "--lambda-api")]
    public void Parse_ScaffoldApiWithLambdaAndResponseStreaming_AcceptsEitherOptionOrder(string first, string second)
    {
        var command = ToolCommandLine.Parse(["scaffold", "api", "Orders", first, second]);

        command.Mode.Should().Be(ToolMode.Scaffold);
        command.Application.Should().Be(new ApplicationSpec(ApplicationKind.Api, "Orders") { ApiLambda = true, ResponseStreaming = true });
    }

    [Theory]
    [InlineData("scaffold api Orders --response-streaming")]
    [InlineData("scaffold job Reports --lambda-event --response-streaming")]
    [InlineData("scaffold ui Admin --response-streaming")]
    [InlineData("scaffold cli Admin --response-streaming")]
    public void Parse_ResponseStreamingWithoutAnApiLambda_IsInvalid(string args)
    {
        ToolCommandLine.Parse(args.Split(' ')).Mode.Should().Be(ToolMode.Invalid);
    }

    [Fact]
    public void Parse_ScaffoldCli_ReturnsACliApplication()
    {
        var command = ToolCommandLine.Parse(["scaffold", "cli", "Admin"]);

        command.Mode.Should().Be(ToolMode.Scaffold);
        command.Application.Should().Be(new ApplicationSpec(ApplicationKind.Cli, "Admin"));
    }

    [Theory]
    [InlineData("scaffold cli Admin --container")]
    [InlineData("scaffold cli Admin --lambda-api")]
    [InlineData("scaffold cli Admin --lambda-event")]
    [InlineData("scaffold cli Admin --job-mode once")]
    [InlineData("scaffold cli Admin --no-swagger")]
    [InlineData("scaffold cli Admin --swagger-theme")]
    public void Parse_ScaffoldCliWithAHostOption_IsInvalid(string args)
    {
        ToolCommandLine.Parse(args.Split(' ')).Mode.Should().Be(ToolMode.Invalid);
    }

    [Fact]
    public void Parse_BootstrapWithCli_PlansACliApplication()
    {
        var command = ToolCommandLine.Parse(["bootstrap", "Shop", "--cli", "Admin", "--no-tests"]);

        command.Mode.Should().Be(ToolMode.Bootstrap);
        command.SolutionName.Should().Be("Shop");
        command.Application.Should().Be(new ApplicationSpec(ApplicationKind.Cli, "Admin"));
        command.TestProjects.Should().BeFalse();
    }

    [Theory]
    [InlineData("bootstrap Shop --cli")]
    [InlineData("bootstrap Shop --cli Admin --cli Other")]
    public void Parse_BootstrapCliWithoutOneName_IsInvalid(string args)
    {
        ToolCommandLine.Parse(args.Split(' ')).Mode.Should().Be(ToolMode.Invalid);
    }

    [Fact]
    public void Usages_ListTheCliKind()
    {
        ToolCommandLine.ScaffoldUsage.Should().Contain("api|job|ui|cli <Name>");
        ToolCommandLine.BootstrapUsage.Should().Contain("--cli <Name>");
    }
}
