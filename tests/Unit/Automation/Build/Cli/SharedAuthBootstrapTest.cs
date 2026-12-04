using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli;

public sealed class SharedAuthBootstrapTest
{
    [Theory]
    [InlineData(ApplicationKind.Job, false)]
    [InlineData(ApplicationKind.Api, true)]
    public void Bootstrap_SharedSettingsOnlyIncludeAuthForWebApplications(ApplicationKind kind, bool expectedAuth)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-auth-bootstrap-").FullName;
        try
        {
            var plan = new SolutionPlan("Example", root, SolutionLayout.Default, [new ApplicationSpec(kind, "Orders")])
            {
                SharedAppSettings = true,
                TestKinds = []
            };
            SolutionBootstrapper.Create(plan, ToolkitSolutionFixture.Versions);

            var settingsPath = Path.Combine(root, "src", "Library", "Bootstrap", "appsettings.json");
            var settings = JsonNode.Parse(File.ReadAllText(settingsPath))!.AsObject();
            settings.ContainsKey("AuthService").Should().Be(expectedAuth);
            var appSettings = File.ReadAllText(Path.Combine(root, "src", "Library", "Infrastructure", "Entity", "Configuration", "AppSettings.cs"));
            appSettings.Contains("class AppSettings : IAuthServiceAppSettings", StringComparison.Ordinal).Should().Be(expectedAuth);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }
}
