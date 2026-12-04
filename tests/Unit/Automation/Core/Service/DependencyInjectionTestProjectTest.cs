using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using AwesomeAssertions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class DependencyInjectionTestProjectTest
{
    private static readonly ToolkitPackageVersions Versions = new(new Dictionary<string, string>
    {
        ["Anarchy.Toolkit.Testing.Runtime.Web"] = "1.0.0"
    });
    private static readonly ApplicationSpec App = new(ApplicationKind.Api, "Orders");

    [Fact]
    public void Ensure_AddsReferencesAndTestOnlyOnce()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-project-").FullName;
        try
        {
            var directory = Path.Combine(root, "tests", "Integration");
            Directory.CreateDirectory(directory);
            var project = Path.Combine(directory, "Integration.csproj");
            File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\">\n</Project>\n");

            DependencyInjectionTestProject.Ensure(root, "tests/Integration", project, SolutionLayout.Default, App, "Shop", Versions);
            var first = File.ReadAllText(project);
            DependencyInjectionTestProject.Ensure(root, "tests/Integration", project, SolutionLayout.Default, App, "Shop", Versions);

            File.ReadAllText(project).Should().Be(first);
            var xml = XDocument.Parse(first);
            xml.Descendants("PackageReference").Should().HaveCount(3);
            xml.Descendants("ProjectReference").Should().ContainSingle();
            xml.Descendants("OutputType").Single().Value.Should().Be("Exe");
            File.Exists(Path.Combine(directory, "Orders", "EntryPointDependencyInjectionTest.cs")).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Preflight_WhenUserTestExists_DoesNotChangeProjectOrTest()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-project-conflict-").FullName;
        try
        {
            var directory = Path.Combine(root, "tests", "Integration");
            Directory.CreateDirectory(Path.Combine(directory, "Orders"));
            var project = Path.Combine(directory, "Integration.csproj");
            const string projectContent = "<Project Sdk=\"Microsoft.NET.Sdk\">\n</Project>\n";
            File.WriteAllText(project, projectContent);
            var test = Path.Combine(directory, "Orders", "EntryPointDependencyInjectionTest.cs");
            File.WriteAllText(test, "User-owned test");

            var act = () => DependencyInjectionTestProject.Preflight(root, "tests/Integration", project, SolutionLayout.Default, App, "Shop", Versions);

            act.Should().Throw<DependencyInjectionTestConflictException>().WithMessage("*already exists*");
            File.ReadAllText(test).Should().Be("User-owned test");
            File.ReadAllText(project).Should().Be(projectContent);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Find_RespectsTestRootAndAliasAndIgnoresUnlistedProjects()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-project-alias-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".fallout"));
            File.WriteAllText(Path.Combine(root, ".fallout", "parameters.json"),
                """{ "Solution": "Shop.sln", "TestsRoot": "specs/", "TestKindAliases": ["EndToEnd=Acceptance"] }""");
            Directory.CreateDirectory(Path.Combine(root, "specs", "Integration"));
            Directory.CreateDirectory(Path.Combine(root, "specs", "Acceptance"));
            File.WriteAllText(Path.Combine(root, "specs", "Integration", "Integration.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(root, "specs", "Acceptance", "Acceptance.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(root, "Shop.sln"), """
                Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Acceptance", "specs\\Acceptance\\Acceptance.csproj", "{1}"
                EndProject
                """);

            DependencyInjectionTestProject.Find(root).Should().Be("specs/Acceptance");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Preflight_WhenProjectUsesAnotherFramework_RejectsIt()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-project-framework-").FullName;
        try
        {
            var directory = Path.Combine(root, "tests", "Integration");
            Directory.CreateDirectory(directory);
            var project = Path.Combine(directory, "Integration.csproj");
            File.WriteAllText(project, "<Project><ItemGroup><PackageReference Include=\"NUnit\" /></ItemGroup></Project>");

            var act = () => DependencyInjectionTestProject.Preflight(root, "tests/Integration", project, SolutionLayout.Default, App, "Shop", Versions);

            act.Should().Throw<IncompatibleTestFrameworkException>().WithMessage("*another test framework*");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
