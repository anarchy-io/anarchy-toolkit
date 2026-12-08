using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli;

public sealed class BootstrapProjectReferencesTest
{
    [Theory]
    [InlineData(LayeringMode.Folder, false)]
    [InlineData(LayeringMode.Prefix, true)]
    public void Bootstrap_CommonReferencesThePrimaryProjectForRepresentativeLayouts(
        LayeringMode mode,
        bool singleApplication)
    {
        var root = Directory
            .CreateTempSubdirectory("anarchy-bootstrap-references-")
            .FullName;

        try
        {
            var layout = Layout(mode, singleApplication);

            var app = new ApplicationSpec(ApplicationKind.Api, "Shop");

            var plan = new SolutionPlan("Example", root, layout, [app])
            {
                TestKinds = ["Unit"]
            };

            SolutionBootstrapper.Create(plan, ToolkitSolutionFixture.Versions);

            var expectedProject = singleApplication
                ? layout.ProjectPath(app)
                : layout.LibraryProjectPath("Runtime");

            CommonReferences(root)
                .Should()
                .ContainSingle()
                .Which
                .Should()
                .Be(Path.GetFullPath(Path.Combine(root, expectedProject)));

            if (mode != LayeringMode.Prefix || !singleApplication)
            {
                return;
            }

            layout.ProjectName(app)
                  .Should()
                  .Be("Apps.Shop");

            File.Exists(Path.Combine(root, "src", "Library.Runtime", "Library.Runtime.csproj"))
                .Should()
                .BeFalse();

            File.Exists(Path.Combine(root, "src", "Runtime", "Runtime.csproj"))
                .Should()
                .BeFalse();
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public void ScaffoldTests_AfterNoTestsMonorepoBootstrapReferencesTheOutermostLibrary()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-scaffold-common-").FullName;

        try
        {
            var layout = Layout(LayeringMode.Folder, singleApplication: false);

            var app = new ApplicationSpec(ApplicationKind.Api, "Shop");

            SolutionBootstrapper.Create(
                new SolutionPlan("Example", root, layout, [app]),
                ToolkitSolutionFixture.Versions);

            LayeringConfiguration.Write(root, layout);

            File.Exists(Path.Combine(root, "tests", "Common", "Common.csproj"))
                .Should()
                .BeFalse();

            var workspace = SolutionWorkspace.Load(root);
            var preferences = AutomationPreferences.Read(root);
            var plan = TestProjectScaffolder.Plan(root, "Unit", new(), preferences);

            TestProjectScaffolder.Add(
                root,
                "Example.sln",
                plan,
                false,
                ToolkitSolutionFixture.Versions,
                null,
                workspace);

            var outermostLibrary = Path.GetFullPath(
                Path.Combine(root, layout.LibraryProjectPath("Runtime")));

            File.Exists(outermostLibrary)
                .Should()
                .BeTrue();

            CommonReferences(root)
                .Should()
                .ContainSingle()
                .Which.Should()
                .Be(outermostLibrary);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public void Bootstrap_PrefixSingleAppWithoutSavingSuppliesLayoutForLaterScaffolds()
    {
        var root = Directory
            .CreateTempSubdirectory("anarchy-prefix-single-app-")
            .FullName;

        try
        {
            var prompter = new ScriptedPrompter();
            var tool = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, root);

            tool.Run([
                     "bootstrap", "Example", "--output", root, "--layout", "single-app", "--layering", "prefix",
                     "--application-folder", "Shop", "--no-tests"
                 ],
                 interactive: false)
                .Should()
                .Be(0, string.Join("\n", prompter.Errors));

            File.Exists(Path.Combine(root, AutomationPreferences.FileName))
                .Should()
                .BeFalse();

            prompter
                .NextSteps
                .Should()
                .Contain(step => step.StartsWith(
                    "anarchy-toolkit scaffold api Shop --layout single-app --application-folder 'Shop' --layering prefix",
                    StringComparison.Ordinal));

            const string layers = "[\"Core\",\"Infrastructure\",\"Bootstrap\",\"Apps\"]";
            var explicitLayout = new[] {
                "--layout",
                "single-app",
                "--application-folder",
                "Shop",
                "--layering",
                "prefix",
                "--layering-layers",
                layers
            };

            tool.Run(["scaffold", "api", "Shop", .. explicitLayout, "--save-preferences"],
                     interactive: false)
                .Should()
                .Be(0, string.Join("\n", prompter.Errors));

            var savedLayout = SolutionWorkspace.Load(root).Layout;

            savedLayout.IsSingleApplication.Should().BeTrue();
            savedLayout.SingleApplicationProjectName.Should().Be("Shop");
            savedLayout.Layers
                .Should()
                .Equal("Core", "Infrastructure", "Bootstrap", "Apps");

            tool.Run(
                    ["scaffold", "tests", "unit", "--layout", "single-app", "--application-folder", "Shop"],
                     interactive: false)
                .Should()
                .Be(0, string.Join("\n", prompter.Errors));

            File.Exists(Path.Combine(root, "src", "Apps.Shop", "Apps.Shop.csproj"))
                .Should()
                .BeTrue();

            File.Exists(Path.Combine(root, "src", "Library.Runtime", "Library.Runtime.csproj"))
                .Should()
                .BeFalse();

            File.Exists(Path.Combine(root, AutomationPreferences.FileName))
                .Should()
                .BeTrue();

            CommonReferences(root)
                .Should()
                .ContainSingle()
                .Which.Should()
                .Be(Path.GetFullPath(Path.Combine(root, "src", "Apps.Shop", "Apps.Shop.csproj")));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static SolutionLayout Layout(LayeringMode mode, bool singleApplication) => singleApplication
        ? SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Api, "Shop", mode: mode)
        : SolutionLayoutPresets.Create(SolutionLayoutPreset.Monorepo, mode: mode);

    private static IReadOnlyList<string> CommonReferences(string root)
    {
        var project = Path.Combine(root, "tests", "Common", "Common.csproj");

        return XDocument.Load(project)
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => Path.GetFullPath(
                ((string)element.Attribute("Include")!)
                .Replace('\\', Path.DirectorySeparatorChar),
                Path.GetDirectoryName(project)!))
            .ToArray();
    }
}
