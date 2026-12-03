using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using Anarchy.Toolkit.Automation.Core.Entity;
using AwesomeAssertions;
using Moq;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli.Wizard;

public class SpectreWizardPrompterTest
{
    [Fact]
    public void SelectOne_GivenEnter_SelectsTheFirstBooleanAndEnumChoice()
    {
        var prompter = CreatePrompter(ConsoleKey.Enter, ConsoleKey.Enter);

        prompter.SelectOne("Settings", [true, false], value => value ? "Shared" : "Isolated").Should().BeTrue();
        prompter.SelectOne("Layering", [LayeringMode.Prefix, LayeringMode.Folder], value => value.ToString())
            .Should().Be(LayeringMode.Prefix);
    }

    [Fact]
    public void SelectOne_GivenDownAndEnter_SelectsTheOtherChoice()
    {
        var prompter = CreatePrompter(ConsoleKey.DownArrow, ConsoleKey.Enter);

        prompter.SelectOne("Settings", [true, false], value => value ? "Shared" : "Isolated").Should().BeFalse();
    }

    [Fact]
    public void ShowHelp_GivenRedirectedOutput_WritesPlainUnwrappedCommands()
    {
        var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings {
            Out = new AnsiConsoleOutput(output),
            Ansi = AnsiSupport.Yes,
            Interactive = InteractionSupport.No,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });

        new SpectreWizardPrompter(console).ShowHelp();

        var text = output.ToString();
        text.Should().Contain("anarchy-toolkit bootstrap <name> [--output <dir>]")
            .And.Contain("--isolated-app-settings").And.Contain("--no-tests")
            .And.Contain("anarchy-toolkit scaffold api|job|ui <Name>")
            .And.Contain("--layering-application-folders <JSON object>")
            .And.NotContain("\u001b[").And.NotContain("╭").And.NotContain("[bold");
        text.Split('\n').Should().Contain(line => line.StartsWith("anarchy-toolkit boilerplate diff", StringComparison.Ordinal));
    }

    [Fact]
    public void ShowHelp_GivenInteractiveOutput_UsesColorAndSpacing()
    {
        var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings {
            Out = new AnsiConsoleOutput(output),
            Ansi = AnsiSupport.Yes,
            ColorSystem = ColorSystemSupport.Standard,
            Interactive = InteractionSupport.Yes,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });

        new SpectreWizardPrompter(console).ShowHelp();

        output.ToString().Should().Contain("\u001b[").And.Contain("Anarchy toolkit commands")
            .And.Contain("anarchy-toolkit bootstrap").And.Contain("Guided setup of a new solution.");
    }

    private static SpectreWizardPrompter CreatePrompter(params ConsoleKey[] keys)
    {
        var real = AnsiConsole.Create(new AnsiConsoleSettings {
            Out = new AnsiConsoleOutput(new StringWriter()),
            Ansi = AnsiSupport.Yes,
            Interactive = InteractionSupport.Yes,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });
        var pending = new Queue<ConsoleKey>(keys);
        var input = new Mock<IAnsiConsoleInput>();
        input.Setup(value => value.IsKeyAvailable()).Returns(() => pending.Count > 0);
        input.Setup(value => value.ReadKeyAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult<ConsoleKeyInfo?>(new ConsoleKeyInfo('\0', pending.Dequeue(), false, false, false)));
        var console = new Mock<IAnsiConsole>();
        console.SetupGet(value => value.Profile).Returns(real.Profile);
        console.SetupGet(value => value.Cursor).Returns(real.Cursor);
        console.SetupGet(value => value.Input).Returns(input.Object);
        console.SetupGet(value => value.ExclusivityMode).Returns(real.ExclusivityMode);
        console.SetupGet(value => value.Pipeline).Returns(real.Pipeline);
        console.Setup(value => value.Write(It.IsAny<IRenderable>())).Callback<IRenderable>(real.Write);
        console.Setup(value => value.WriteAnsi(It.IsAny<Action<AnsiWriter>>())).Callback<Action<AnsiWriter>>(real.WriteAnsi);
        return new SpectreWizardPrompter(console.Object);
    }
}
