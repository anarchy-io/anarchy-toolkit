using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Service;

public class TestProjectScaffolderTest
{
    [Fact]
    public void Add_ForAnExistingTestSuite_AddsSourceAndCommonReferencesAndMirrorFolderOnlyOnce()
    {
        using var root = new TemporaryRoot();
        var sourceProject = root.File("src/Infrastructure.Persistence/Infrastructure.Persistence.csproj", ProjectFile);
        var testProject = root.File("tests/Unit/Unit.csproj", ProjectFile);
        root.File("tests/Common/Common.csproj", ProjectFile);
        var preferences = AutomationPreferences.Parse("{}");

        var projectCount = Directory.EnumerateFiles(root.Path, "*.csproj", SearchOption.AllDirectories).Count();
        var plan = TestProjectScaffolder.Plan(root.Path, "unit", new(), preferences, "src/Infrastructure.Persistence/Infrastructure.Persistence.csproj");
        plan.TestProjectExists.Should().BeTrue();

        TestProjectScaffolder.Add(root.Path, "MyApp.sln", plan, dryRun: false, new ToolkitPackageVersions(new Dictionary<string, string>()));
        var folder = Path.Combine(root.Path, "tests", "Unit", "Infrastructure", "Persistence");
        Directory.Exists(folder).Should().BeTrue();
        var references = ProjectReferences(testProject);
        references.Should().HaveCount(2);
        references.Should().Contain(reference => PathsEqual(reference, sourceProject));
        references.Should().Contain(reference => PathsEqual(reference, Path.Combine(root.Path, "tests", "Common", "Common.csproj")));

        var repeatedPlan = TestProjectScaffolder.Plan(root.Path, "Unit", new(), preferences,
            "src/Infrastructure.Persistence/Infrastructure.Persistence.csproj");
        repeatedPlan.TestProjectExists.Should().BeTrue();
        TestProjectScaffolder.Add(root.Path, "MyApp.sln", repeatedPlan, dryRun: false,
            new ToolkitPackageVersions(new Dictionary<string, string>()));

        ProjectReferences(testProject).Should().HaveCount(2);
        Directory.Exists(folder).Should().BeTrue();
        Directory.EnumerateFiles(root.Path, "*.csproj", SearchOption.AllDirectories).Should().HaveCount(projectCount);
    }

    [Fact]
    public void Plan_ForAProjectWithoutAnExistingTestSuite_RejectsItWithoutCreatingProjects()
    {
        using var root = new TemporaryRoot();
        root.File("src/Feature.Events/Feature.Events.csproj", ProjectFile);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"),
            "src/Feature.Events/Feature.Events.csproj");

        act.Should().Throw<TestSuiteProjectNotFoundException>().WithMessage("*must already exist when using --for*");
        Directory.EnumerateFiles(root.Path, "*.csproj", SearchOption.AllDirectories).Should().ContainSingle();
        Directory.Exists(Path.Combine(root.Path, "tests")).Should().BeFalse();
    }

    [Theory]
    [InlineData("outside/Orders.csproj")]
    [InlineData("src/../outside/Orders.csproj")]
    public void Plan_ForAPathOutsideSrc_ThrowsSourceProjectOutsideSrcException(string relativePath)
    {
        using var root = new TemporaryRoot();
        SeedExistingTestProjects(root);
        root.File(relativePath, ProjectFile);
        var testProject = Path.Combine(root.Path, "tests", "Unit", "Unit.csproj");

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"), relativePath);

        act.Should().Throw<SourceProjectOutsideSrcException>();
        File.ReadAllText(testProject).Should().Be(ProjectFile);
    }

    [Fact]
    public void Plan_ForANonProjectFile_ThrowsInvalidSourceProjectExtensionException()
    {
        using var root = new TemporaryRoot();
        SeedExistingTestProjects(root);
        root.File("src/Orders/Orders.txt", ProjectFile);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"), "src/Orders/Orders.txt");

        act.Should().Throw<InvalidSourceProjectExtensionException>();
    }

    [Fact]
    public void Plan_ForAMissingSourceProject_RejectsIt()
    {
        using var root = new TemporaryRoot();
        SeedExistingTestProjects(root);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"), "src/Missing/Missing.csproj");

        act.Should().Throw<SourceProjectNotFoundException>().WithMessage("*does not exist*");
    }

    [Fact]
    public void Plan_ForASymlinkEscapingSrc_ThrowsSourceProjectOutsideSrcException()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = new TemporaryRoot();
        using var outside = new TemporaryRoot();
        SeedExistingTestProjects(root);
        outside.File("Escaped.csproj", ProjectFile);
        var sourceRoot = Directory.CreateDirectory(Path.Combine(root.Path, "src")).FullName;
        Directory.CreateSymbolicLink(Path.Combine(sourceRoot, "Redirect"), outside.Path);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"),
            "src/Redirect/Escaped.csproj");

        act.Should().Throw<SourceProjectOutsideSrcException>();
    }

    [Fact]
    public void Plan_ForASymlinkedSourceRootOutsideSolution_ThrowsSourceProjectOutsideSrcException()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = new TemporaryRoot();
        using var outside = new TemporaryRoot();
        SeedExistingTestProjects(root);
        outside.File("Escaped.csproj", ProjectFile);
        Directory.CreateSymbolicLink(Path.Combine(root.Path, "src"), outside.Path);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"), "src/Escaped.csproj");

        act.Should().Throw<SourceProjectOutsideSrcException>();
    }

    [Fact]
    public void Plan_ForUnsafeProjectName_ThrowsUnsafeSourceProjectNameException()
    {
        using var root = new TemporaryRoot();
        SeedExistingTestProjects(root);
        root.File("src/Feature..Events/Feature..Events.csproj", ProjectFile);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"),
            "src/Feature..Events/Feature..Events.csproj");

        act.Should().Throw<UnsafeSourceProjectNameException>();
    }

    [Fact]
    public void Plan_ForMissingCommonTestProject_ThrowsCommonTestProjectNotFoundException()
    {
        using var root = new TemporaryRoot();
        root.File("tests/Unit/Unit.csproj", ProjectFile);
        root.File("src/Feature.Events/Feature.Events.csproj", ProjectFile);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"),
            "src/Feature.Events/Feature.Events.csproj");

        act.Should().Throw<CommonTestProjectNotFoundException>();
    }

    [Fact]
    public void Plan_ForCommonProjectSymlinkEscape_ThrowsTestProjectPathOutsideRootException()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = new TemporaryRoot();
        using var outside = new TemporaryRoot();
        root.File("tests/Unit/Unit.csproj", ProjectFile);
        root.File("src/Feature/Feature.csproj", ProjectFile);
        outside.File("Common.csproj", ProjectFile);
        Directory.CreateSymbolicLink(Path.Combine(root.Path, "tests", "Common"), outside.Path);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"), "src/Feature/Feature.csproj");

        act.Should().Throw<TestProjectPathOutsideRootException>();
    }

    [Fact]
    public void Plan_ForMirrorFolderSymlinkEscape_ThrowsTestProjectPathOutsideRootException()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = new TemporaryRoot();
        using var outside = new TemporaryRoot();
        SeedExistingTestProjects(root);
        root.File("src/Feature.Events/Feature.Events.csproj", ProjectFile);
        Directory.CreateSymbolicLink(Path.Combine(root.Path, "tests", "Unit", "Feature"), outside.Path);

        var act = () => TestProjectScaffolder.Plan(root.Path, "Unit", new(), AutomationPreferences.Parse("{}"),
            "src/Feature.Events/Feature.Events.csproj");

        act.Should().Throw<TestProjectPathOutsideRootException>();
    }

    [Theory]
    // Nothing that applies to this project: it needs its own runner.
    [InlineData("props", "'$(MSBuildProjectName)' == 'Unit'", "xunit.v3", "", true, true)]
    [InlineData("props", "'$(MSBuildProjectName)' == 'Integration'", "Moq", "", true, true)]
    // Inherited on Microsoft.Testing.Platform: no second reference, but an empty project must still pass.
    [InlineData("props", "'$(MSBuildProjectName)' == 'Integration'", "xunit.v3", "", false, true)]
    [InlineData("targets", "'$(IsTestProject)' == 'true'", "xunit.v3", "", false, true)]
    [InlineData("props", "", "NUnit", "<EnableNUnitRunner>true</EnableNUnitRunner>", false, true)]
    // Inherited on VSTest, which passes without tests by itself.
    [InlineData("props", "", "NUnit", "", false, false)]
    public void Add_ForANewTestSuite_ReferencesTheRunnerUnlessTheProjectInheritsOne(string file, string condition, string package,
        string properties, bool ownRunner, bool testingPlatform)
    {
        using var root = new TemporaryRoot();
        root.File("tests/Common/Common.csproj", ProjectFile);
        root.File("MyApp.slnx", "<Solution />");
        root.File($"tests/Directory.Build.{file}", $"""
            <Project>
              <PropertyGroup>{properties}</PropertyGroup>
              <ItemGroup Condition="{condition}">
                <PackageReference Include="{package}" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);

        var plan = TestProjectScaffolder.Plan(root.Path, "Integration", new(), AutomationPreferences.Parse("{}"));
        TestProjectScaffolder.Add(root.Path, "MyApp.slnx", plan, dryRun: false, new ToolkitPackageVersions(new Dictionary<string, string>()));

        var project = XDocument.Load(Path.Combine(root.Path, "tests", "Integration", "Integration.csproj"));
        project.Descendants("PackageReference").Select(element => (string?)element.Attribute("Include"))
            .Should().Equal(ownRunner ? ["xunit.v3"] : []);
        project.Descendants("Target").Select(element => (string?)element.Attribute("Name"))
            .Should().Equal(testingPlatform ? ["AllowNoTests"] : []);
        project.Descendants("OutputType").Select(element => element.Value).Should().Equal(testingPlatform ? ["Exe"] : []);
    }

    private static void SeedExistingTestProjects(TemporaryRoot root)
    {
        root.File("tests/Unit/Unit.csproj", ProjectFile);
        root.File("tests/Common/Common.csproj", ProjectFile);
    }

    private static IReadOnlyList<string> ProjectReferences(string projectPath) =>
        XDocument.Load(projectPath).Descendants().Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => Path.GetFullPath(((string)element.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar), Path.GetDirectoryName(projectPath)!)).ToArray();

    private static bool PathsEqual(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal);

    private const string ProjectFile = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
        </Project>
        """;

    private sealed class TemporaryRoot : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "anarchy-test-project-scaffolder-" + Guid.NewGuid().ToString("N"));

        public TemporaryRoot() => Directory.CreateDirectory(Path);

        public string File(string relativePath, string content)
        {
            var path = System.IO.Path.Combine(Path, relativePath);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, content);
            return path;
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
