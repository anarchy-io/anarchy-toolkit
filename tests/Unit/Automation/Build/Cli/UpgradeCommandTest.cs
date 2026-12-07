using Anarchy.Toolkit.Automation.Build.Cli.Command;
using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli;

public sealed class UpgradeCommandTest : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("anarchy-upgrade-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    [Theory]
    [InlineData(new[] { "upgrade" }, ToolMode.Upgrade)]
    [InlineData(new[] { "upgrade", "--yes", "--dry-run", "--skip-packages" }, ToolMode.Upgrade)]
    [InlineData(new[] { "upgrade", "--skip-packages", "--skip-boilerplate" }, ToolMode.Invalid)]
    [InlineData(new[] { "upgrade", "--yes", "--yes" }, ToolMode.Invalid)]
    [InlineData(new[] { "upgrade", "--help" }, ToolMode.Help)]
    public void Parse_ReadsTheUpgradeOptions(string[] args, ToolMode expected) =>
        ToolCommandLine.Parse(args).Mode.Should().Be(expected);

    [Fact]
    public void Upgrade_SyncsTheBoilerplateBlocksAfterConfirmation()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".fallout"));
        File.WriteAllText(Path.Combine(_root, ".fallout", "parameters.json"), "{ \"Solution\": \"Shop.sln\" }");
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "Makefile" });
        var makefile = Path.Combine(_root, "Makefile");
        var packaged = File.ReadAllText(makefile);
        File.WriteAllText(makefile, packaged.Replace("# <<< anarchy-toolkit", "stale: ;\n# <<< anarchy-toolkit", StringComparison.Ordinal));
        var prompter = new ScriptedPrompter(true);

        var exitCode = new ToolApplication(prompter, new ToolkitPackageVersions(new Dictionary<string, string>()), _root, TextWriter.Null)
            .Run(["upgrade", "--skip-packages"], interactive: true);

        exitCode.Should().Be(0);
        File.ReadAllText(makefile).Should().NotContain("stale:");
        prompter.Confirmations.Should().ContainSingle();
    }

    [Fact]
    public void Upgrade_DryRunWritesNothing()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".fallout"));
        File.WriteAllText(Path.Combine(_root, ".fallout", "parameters.json"), "{ \"Solution\": \"Shop.sln\" }");
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "Makefile" });
        var makefile = Path.Combine(_root, "Makefile");
        var stale = File.ReadAllText(makefile).Replace("# <<< anarchy-toolkit", "stale: ;\n# <<< anarchy-toolkit", StringComparison.Ordinal);
        File.WriteAllText(makefile, stale);

        new ToolApplication(new ScriptedPrompter(), new ToolkitPackageVersions(new Dictionary<string, string>()), _root, TextWriter.Null)
            .Run(["upgrade", "--skip-packages", "--dry-run"], interactive: true).Should().Be(0);

        File.ReadAllText(makefile).Should().Be(stale);
    }
}
