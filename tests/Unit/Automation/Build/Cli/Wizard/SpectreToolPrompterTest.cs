using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using AwesomeAssertions;
using Spectre.Console;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Wizard;

public class SpectreToolPrompterTest
{
    [Fact]
    public void ShowHelp_GivenRedirectedOutput_WritesPlainUnwrappedCommands()
    {
        var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(output),
            Ansi = AnsiSupport.Yes,
            Interactive = InteractionSupport.No,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });

        new SpectreToolPrompter(console).ShowHelp();

        var text = output.ToString();
        text.Should().Contain("anarchy-toolkit bootstrap <name> [--output <dir>]")
            .And.Contain("--isolated-app-settings").And.Contain("--no-tests")
            .And.Contain("anarchy-toolkit scaffold api|job|ui|cli <Name>")
            .And.Contain("Layout options: --layout monorepo|single-app|packages")
            .And.Contain("--layering-application-folders <JSON object>")
            .And.NotContain("\u001b[").And.NotContain("╭").And.NotContain("[bold");
        text.Split('\n').Should().Contain(line => line.StartsWith("anarchy-toolkit boilerplate diff", StringComparison.Ordinal));
    }

    [Fact]
    public void ShowHelp_GivenInteractiveOutput_UsesColorAndSpacing()
    {
        var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(output),
            Ansi = AnsiSupport.Yes,
            ColorSystem = ColorSystemSupport.Standard,
            Interactive = InteractionSupport.Yes,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });

        new SpectreToolPrompter(console).ShowHelp();

        output.ToString().Should().Contain("\u001b[").And.Contain($"Anarchy toolkit commands (v{ToolVersion.Current})")
            .And.Contain("anarchy-toolkit bootstrap").And.Contain("Guided setup of a new solution.");
    }
}
