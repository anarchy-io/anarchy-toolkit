using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli;

/// <summary>Which test suites get a generated DI test; the end-to-end suite compiles and runs one solution of them.</summary>
public sealed class DependencyInjectionTestScaffoldTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bootstrap_WebApplications_GetDependencyInjectionTestsOnlyInTheEndToEndSuite(bool sharedSettings)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-bootstrap-").FullName;
        try
        {
            var plan = new SolutionPlan("Shop", root, SolutionLayout.Default, Applications())
            {
                TestKinds = ["Unit", "EndToEnd"],
                SharedAppSettings = sharedSettings
            };
            SolutionBootstrapper.Create(plan, ToolkitSolutionFixture.Versions);

            AssertGeneratedTests(root, "EndToEnd");
            Directory.Exists(Path.Combine(root, "tests", "Unit", "Orders")).Should().BeFalse();
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scaffold_WebApplicationsAndTestSuiteInEitherOrder_GetDependencyInjectionTests(bool testsFirst)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-scaffold-").FullName;
        try
        {
            var prompter = new ScriptedPrompter();
            var tool = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, root);
            tool.Run(["bootstrap", "Shop", "--output", root, "--no-tests"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            if (testsFirst)
            {
                tool.Run(["scaffold", "tests", "integration"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            }

            foreach (var (kind, name) in new[] { ("api", "Orders"), ("ui", "Admin"), ("job", "Worker") })
            {
                tool.Run(["scaffold", kind, name], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            }

            if (!testsFirst)
            {
                tool.Run(["scaffold", "tests", "integration"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            }

            AssertGeneratedTests(root, "Integration");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static ApplicationSpec[] Applications() => [
        new(ApplicationKind.Api, "Orders"),
        new(ApplicationKind.Ui, "Admin"),
        new(ApplicationKind.Job, "Worker")
    ];

    private static void AssertGeneratedTests(string root, string kind)
    {
        var directory = Path.Combine(root, "tests", kind);
        File.Exists(Path.Combine(directory, "Orders", "EntryPointDependencyInjectionTest.cs")).Should().BeTrue();
        File.Exists(Path.Combine(directory, "Admin", "EntryPointDependencyInjectionTest.cs")).Should().BeTrue();
        Directory.Exists(Path.Combine(directory, "Worker")).Should().BeFalse();
    }
}
