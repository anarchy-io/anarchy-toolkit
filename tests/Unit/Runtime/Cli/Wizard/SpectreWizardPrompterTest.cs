using Anarchy.Toolkit.Runtime.Cli.Command;
using Anarchy.Toolkit.Runtime.Cli.Wizard;
using AwesomeAssertions;
using Moq;
using Spectre.Console;
using Spectre.Console.Rendering;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Cli.Wizard;

public partial class SpectreWizardPrompterTest
{
    private enum Choice
    {
        First,
        Second
    }

    [Fact]
    public void SelectOne_GivenEnter_SelectsTheFirstBooleanAndEnumChoice()
    {
        var prompter = CreatePrompter(ConsoleKey.Enter, ConsoleKey.Enter);

        prompter.SelectOne("Settings", [true, false], value => value ? "Shared" : "Isolated").Should().BeTrue();
        prompter.SelectOne("Choice", [Choice.Second, Choice.First], value => value.ToString()).Should().Be(Choice.Second);
    }

    [Fact]
    public void SelectOne_GivenDownAndEnter_SelectsTheOtherChoice()
    {
        var prompter = CreatePrompter(ConsoleKey.DownArrow, ConsoleKey.Enter);

        prompter.SelectOne("Settings", [true, false], value => value ? "Shared" : "Isolated").Should().BeFalse();
    }

    [Fact]
    public void ShowUsage_GivenRedirectedOutput_WritesPlainLines()
    {
        var output = new StringWriter();
        var prompter = new SpectreWizardPrompter(CreateConsole(output, InteractionSupport.No));

        prompter.ShowUsage(Usage());

        output.ToString().ReplaceLineEndings("\n").Should().Be(
            "my-tool commands:\nmy-tool greet [<name>]\n  Say [hello].\nOptions: --quiet\nDone.\n");
    }

    [Fact]
    public void ShowUsage_GivenInteractiveOutput_EscapesMarkupAndUsesColor()
    {
        var output = new StringWriter();
        var prompter = new SpectreWizardPrompter(CreateConsole(output, InteractionSupport.Yes));

        prompter.ShowUsage(Usage());

        output.ToString().Should().Contain("\u001b[").And.Contain("my-tool greet [<name>]").And.Contain("Say [hello].")
            .And.Contain("Options").And.Contain("Done.");
    }

    [Fact]
    public void RunWithProgress_GivenRedirectedOutput_CompletesEachMessage()
    {
        var output = new StringWriter();
        var prompter = new SpectreWizardPrompter(CreateConsole(output, InteractionSupport.No));

        prompter.RunWithProgress("Working", progress => {
            progress("One");
            progress("Two");
        });

        AnsiEscapeRegex().Replace(output.ToString(), "")
            .Should().Contain("✓ One").And.Contain("✓ Two");
    }

    private static CliUsage Usage() =>
        new("my-tool commands", [new CliCommandUsage("my-tool greet [<name>]", "Say [hello].")], "Done.")
        {
            Sections = [new CliUsageSection("Options", "--quiet")]
        };

    private static IAnsiConsole CreateConsole(StringWriter output, InteractionSupport interactive) =>
        AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(output),
            Ansi = AnsiSupport.Yes,
            ColorSystem = ColorSystemSupport.Standard,
            Interactive = interactive,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });

    private static SpectreWizardPrompter CreatePrompter(params ConsoleKey[] keys)
    {
        var real = AnsiConsole.Create(new AnsiConsoleSettings
        {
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

    [GeneratedRegex("\u001b\\[[0-9;]*m", RegexOptions.None, 1000)]
    private static partial Regex AnsiEscapeRegex();
}
