using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli.Fixture;
using AwesomeAssertions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

public sealed class SingleApplicationCommonReferenceTest
{
    [Theory]
    [InlineData("api")]
    [InlineData("job")]
    [InlineData("ui")]
    public void ScaffoldApplication_AddsItsReferenceToConfiguredCommonWithoutReplacingOtherFiles(string kind)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-single-common-reference-").FullName;
        try
        {
            var prompter = new ScriptedPrompter();
            var tool = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, root);
            tool.Run(["bootstrap", "Example", "--output", root, "--layout", "single-app", "--layering", "prefix",
                    "--application-folder", "Shop", "--save-preferences", "--no-tests"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));

            AutomationPreferences.Read(root)
                .With("build.testsRoot", "\"acceptance\"")
                .With("tests.commonProject", "\"SharedTests\"")
                .Save(root);
            tool.Run(["scaffold", "tests", "unit"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));

            var commonDirectory = Path.Combine(root, "acceptance", "SharedTests");
            var commonProject = Path.Combine(commonDirectory, "SharedTests.csproj");
            var referencesBefore = ProjectReferences(commonProject);
            referencesBefore.Should().ContainSingle().Which.Should().Be(Path.GetFullPath(Path.Combine(root, "src", "Library.Bootstrap", "Library.Bootstrap.csproj")));
            const string userReadme = "User-owned Common notes; leave this unchanged.\n";
            var userReadmePath = Path.Combine(commonDirectory, "README.md");
            File.WriteAllText(userReadmePath, userReadme);
            var projectBefore = File.ReadAllText(commonProject).Replace("</Project>", "  <!-- User-owned project note. -->\n</Project>", StringComparison.Ordinal);
            File.WriteAllText(commonProject, projectBefore);

            tool.Run(["scaffold", kind, "Shop"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));

            var applicationProject = Path.Combine(root, "src", "Apps.Shop", "Apps.Shop.csproj");
            var referencesAfter = ProjectReferences(commonProject);
            referencesAfter.Should().HaveCount(2)
                .And.Contain(Path.GetFullPath(Path.Combine(root, "src", "Library.Bootstrap", "Library.Bootstrap.csproj")))
                .And.Contain(Path.GetFullPath(applicationProject));
            File.ReadAllText(userReadmePath).Should().Be(userReadme);

            var relativeReference = Path.GetRelativePath(commonDirectory, applicationProject).Replace('/', '\\');
            var newline = projectBefore.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var addedItemGroup = $"  <ItemGroup>{newline}    <ProjectReference Include=\"{relativeReference}\" />{newline}  </ItemGroup>{newline}";
            File.ReadAllText(commonProject).Replace(addedItemGroup, "", StringComparison.Ordinal).Should().Be(projectBefore);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static IReadOnlyList<string> ProjectReferences(string projectPath) =>
        XDocument.Load(projectPath).Descendants().Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => Path.GetFullPath(((string)element.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar), Path.GetDirectoryName(projectPath)!))
            .ToArray();
}
