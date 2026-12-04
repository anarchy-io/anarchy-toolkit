using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;
using Spectre.Console;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli;

public class ScaffoldTestsForProjectTest(ToolkitSolutionFixture fixture)
{
    [Fact]
    public void Run_ForAnExistingBootstrappedSuite_AddsReferenceAndMirrorFolderIdempotently()
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-scaffold-tests-for-" + Guid.NewGuid().ToString("N"));
        try
        {
            fixture.CopyTo(root);
            var sourceProjectPath = Path.Combine(root, "src", "Feature.Events", "Feature.Events.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(sourceProjectPath)!);
            File.WriteAllText(sourceProjectPath, """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
                </Project>
                """);
            SolutionFiles.Add(root, "MyApp.sln", ["src/Feature.Events/Feature.Events.csproj"]);

            var prompter = new ScriptedPrompter();
            var application = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, root);
            application.Run(["scaffold", "tests", "unit"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            var projectCount = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories).Count();
            application.Run(["scaffold", "tests", "unit", "--for", "src/Feature.Events/Feature.Events.csproj"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));

            var testProject = Path.Combine(root, "tests", "Unit", "Unit.csproj");
            var referencesBefore = ProjectReferences(testProject);
            referencesBefore.Should().Contain(reference => PathsEqual(reference, sourceProjectPath));
            referencesBefore.Should().Contain(reference => PathsEqual(reference, Path.Combine(root, "tests", "Common", "Common.csproj")));
            Directory.Exists(Path.Combine(root, "tests", "Unit", "Feature", "Events")).Should().BeTrue();

            application.Run(["scaffold", "tests", "unit", "--for", "src/Feature.Events/Feature.Events.csproj"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));

            ProjectReferences(testProject).Should().HaveCount(referencesBefore.Count);
            Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories).Should().HaveCount(projectCount);
            File.Exists(sourceProjectPath).Should().BeTrue();
            Directory.Exists(Path.Combine(root, "tests", "Unit", "Feature", "Events")).Should().BeTrue();
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Help_ListsTheForOption()
    {
        var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(output),
            Ansi = AnsiSupport.No,
            Interactive = InteractionSupport.No,
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false }
        });
        var application = new ToolApplication(new SpectreToolPrompter(console), ToolkitSolutionFixture.Versions, Path.GetTempPath(), output);

        application.Run(["--help"], interactive: false).Should().Be(0);

        output.ToString().Should().Contain("scaffold tests [unit|integration|endtoend] [--for <src-project.csproj>]");
    }

    private static IReadOnlyList<string> ProjectReferences(string projectPath) =>
        XDocument.Load(projectPath).Descendants().Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => Path.GetFullPath(((string)element.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar), Path.GetDirectoryName(projectPath)!)).ToArray();

    private static bool PathsEqual(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal);
}
