using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using Anarchy.Toolkit.Automation.Core.Entity;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Wizard;

public class EntryPointWizardTest
{
    [Fact]
    public void Ask_Cli_AsksNothingAndKeepsTheApplication()
    {
        var prompter = new ScriptedPrompter();
        var app = new ApplicationSpec(ApplicationKind.Cli, "Admin");

        EntryPointWizard.Ask(prompter, app).Should().Be(app);
        prompter.Confirmations.Should().BeEmpty();
    }

    [Fact]
    public void Labels_DescribeTheCliKind()
    {
        Labels.Of(ApplicationKind.Cli).Should().Be("CLI");
        Labels.DescribeKind(ApplicationKind.Cli).Should().Contain("Anarchy.Toolkit.Runtime.Cli");
    }
}
