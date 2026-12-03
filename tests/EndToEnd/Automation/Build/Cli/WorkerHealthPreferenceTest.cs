using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

public sealed class WorkerHealthPreferenceTest(ToolkitSolutionFixture fixture)
{
    [Fact]
    public void ScaffoldContainerJob_OnlySavesHealthWhenRequested()
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-worker-preference-" + Guid.NewGuid());
        try
        {
            fixture.CopyTo(root);
            var prompter = new ScriptedPrompter();
            var application = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, root);

            application.Run(["scaffold", "job", "First", "--container"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));
            AutomationPreferences.Read(root).Get<string>("workers.health").Should().BeNull();

            application.Run(["scaffold", "job", "Second", "--container", "--save-preferences"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));
            AutomationPreferences.Read(root).Get<string>("workers.health").Should().Be("inProcess");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }
}
