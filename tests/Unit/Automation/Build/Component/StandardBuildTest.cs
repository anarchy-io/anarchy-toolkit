using Anarchy.Toolkit.Automation.Build.Component;
using Anarchy.Toolkit.Automation.Build.Core.Entity.Build;
using AwesomeAssertions;
using Fallout.Common;
using Fallout.Common.IO;
using Fallout.Persistence.Solution.Model;
using Fallout.Solutions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Component;

public class StandardBuildTest
{
    [Theory]
    [InlineData("Unit", "Unit", true)]
    [InlineData("Tests.Unit.Core", "Unit", true)]
    [InlineData("MyService.Unit.Tests", "Unit", true)]
    [InlineData("MyService.Tests.Unit", "unit", true)]
    [InlineData("Tests.Integration.Web", "Unit", false)]
    [InlineData("Unit.Conversions", "Unit", false)]
    [InlineData("Community.Tests", "Unit", false)]
    [InlineData("EndToEnd", "EndToEnd", true)]
    [InlineData("MyService.Tests.EndToEnd", "EndToEnd", true)]
    [InlineData("MyService.EndToEnd.Tests", "endtoend", true)]
    [InlineData("MyService.Tests.Acceptance", "EndToEnd", false)]
    public void MatchesTestKind_GivenProjectName_ReturnsExpected(string projectName, string kind, bool expected)
    {
        // Act
        var result = IStandardBuild.MatchesTestKind(projectName, kind);

        // Assert
        result.Should()
            .Be(expected);
    }

    [Fact]
    public void ParseTestKindAliases_GroupsAliasesByKind()
    {
        var aliases =
            IStandardBuild.ParseTestKindAliases(["EndToEnd=Acceptance", "endtoend = Smoke", "Integration=Contract"]);

        aliases["ENDTOEND"]
            .Should()
            .Equal("Acceptance", "Smoke");

        aliases["Integration"]
            .Should()
            .Equal("Contract");

        aliases["Integration"]
            .Any(alias => IStandardBuild.MatchesTestKind("Api.Tests.Contract", alias))
            .Should()
            .BeTrue();

        var invalid = () => IStandardBuild.ParseTestKindAliases(["Acceptance"]);
        invalid.Should()
            .Throw<ArgumentException>()
            .WithMessage("*Kind=Alias*");
    }

    [Fact]
    public void ParseAppNames_GivenCommaSeparatedNames_TrimsAndDeduplicates()
    {
        // Act
        var result = IStandardBuild.ParseAppNames(" Orders, Payments,,orders ");

        // Assert
        result.Should()
            .Equal("Orders", "Payments");
    }

    [Theory]
    [InlineData("src", "Exe", true)]
    [InlineData("src", "Library", false)]
    [InlineData("tests", "Exe", false)]
    public void IsRunnableProject_GivenProjectFile_ReturnsExpected(string directory, string outputType, bool expected)
    {
        // Arrange
        var root = AbsolutePath.Create(Path.GetTempPath()) / Guid.NewGuid()
            .ToString("N");

        var projectFile = root / directory / "App" / "App.csproj";
        projectFile.WriteAllText(
            $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>{outputType}</OutputType></PropertyGroup></Project>");

        try
        {
            // Act
            var result = IStandardBuild.IsRunnableProject(projectFile);

            // Assert
            result.Should()
                .Be(expected);
        }
        finally
        {
            root.DeleteDirectory();
        }
    }

    [Fact]
    public void IsRunnableProject_GivenSourceDirectory_OnlyAcceptsProjectsBelowIt()
    {
        var root = AbsolutePath.Create(Path.GetTempPath()) / Guid.NewGuid()
            .ToString("N");

        var inCode = root / "code" / "App" / "App.csproj";
        var inSrc = root / "src" / "App" / "App.csproj";
        foreach (var project in new[] {
                     inCode,
                     inSrc
                 })
        {
            project.WriteAllText("<Project><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup></Project>");
        }

        try
        {
            IStandardBuild.IsRunnableProject(inCode, root / "code")
                .Should()
                .BeTrue();

            IStandardBuild.IsRunnableProject(inSrc, root / "code")
                .Should()
                .BeFalse();
        }
        finally
        {
            root.DeleteDirectory();
        }
    }

    [Fact]
    public void IsInDirectory_GivenFilesystemRoot_RecognizesDescendant()
    {
        var root = AbsolutePath.Create(Path.GetPathRoot(Path.GetTempPath())!);
        var child = AbsolutePath.Create(Path.Combine(root.ToString(), "project", "App.csproj"));

        IStandardBuild.IsInDirectory(child, root).Should().BeTrue();
    }

    [Fact]
    public void IsInDirectory_GivenDifferentCase_UsesHostPathComparison()
    {
        var root = AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "AnarchySource"));
        var child = AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "anarchysource", "App.csproj"));
        var sibling = AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "AnarchySourceOther", "App.csproj"));

        IStandardBuild.IsInDirectory(child, root).Should().Be(OperatingSystem.IsWindows());
        IStandardBuild.IsInDirectory(sibling, root).Should().BeFalse();
    }

    [Fact]
    public void SelectTestProjects_GivenProjectsOfTheKind_ReportsThoseWithoutTheirOwnRunnerAsSkipped()
    {
        var root = AbsolutePath.Create(Path.GetTempPath()) / $"standard-build-{Guid.NewGuid():N}";
        var model = new SolutionModel();
        const string common = """<ItemGroup><ProjectReference Include="../Common/Common.csproj" /></ItemGroup>""";
        foreach (var (path, content) in new[] {
                     ("tests/Orders/Orders.Tests.Unit.csproj", """<ItemGroup><PackageReference Include="xunit.v3" /></ItemGroup>"""),
                     ("tests/Billing/Billing.Tests.Unit.csproj", common),
                     ("tests/Kit/Kit.Tests.Unit.csproj", "<PropertyGroup><IsTestProject>false</IsTestProject></PropertyGroup>" + common),
                     ("other/Other.Tests.Unit.csproj", common),
                     ("tests/Integration/Integration.csproj", common)
                 })
        {
            (root / path).WriteAllText($"""<Project Sdk="Microsoft.NET.Sdk">{content}</Project>""");
            model.AddProject(path);
        }

        try
        {
            IStandardBuild build = new SolutionBuild(root, new Solution(model, root / "test.sln"));

            var (projects, skipped) = build.SelectTestProjects("Unit");

            projects.Select(project => project.Name).Should().Equal("Orders.Tests.Unit");
            skipped.Select(project => project.Name).Should().Equal("Billing.Tests.Unit");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private sealed class SolutionBuild(AbsolutePath root, Solution solution) : FalloutBuild, IStandardBuild
    {
        AbsolutePath IFalloutBuild.RootDirectory => root;
        Solution IDefaultBuild.Solution => solution;
        public IReadOnlyCollection<Artifact> Artifacts => [];
    }
}
