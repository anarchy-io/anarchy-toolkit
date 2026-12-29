using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using Anarchy.Toolkit.Automation.Core.Entity;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Wizard;

public class EntryPointWizardTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ask_ApiWithLambda_OffersResponseStreamingWithDefaultNo(bool streaming)
    {
        var prompter = new ScriptedPrompter(false, true, streaming);
        var app = new ApplicationSpec(ApplicationKind.Api, "Orders");

        EntryPointWizard.Ask(prompter, app).Should().Be(app with { ApiLambda = true, ResponseStreaming = streaming });
        prompter.Confirmations.Should().Equal(
            ("Add a container web entry point?", false),
            ("Add an API Gateway Lambda entry point?", false),
            ("Add a response-streaming Lambda entry point?", false));
    }

    [Fact]
    public void Ask_ApiWithoutLambda_SkipsResponseStreaming()
    {
        var prompter = new ScriptedPrompter(false, false);
        var app = new ApplicationSpec(ApplicationKind.Api, "Orders");

        EntryPointWizard.Ask(prompter, app).Should().Be(app);
        prompter.Confirmations.Should().HaveCount(2);
    }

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
