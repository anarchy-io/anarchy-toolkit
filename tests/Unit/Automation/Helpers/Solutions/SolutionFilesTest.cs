using Anarchy.Toolkit.Automation.Helpers.Solutions;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Helpers.Solutions;

public sealed class SolutionFilesTest
{
    [Fact]
    public void Add_PlacesProjectsInDirectoryFoldersOrAtTheRootAndSkipsListedProjects()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-solution-files-").FullName;
        try
        {
            var solution = SolutionFiles.Create(root, "Shop");
            SolutionFiles.Add(root, "Shop.sln", ["build/_build.csproj"], inRoot: true);
            SolutionFiles.Add(root, "Shop.sln", ["src/Core/Core.csproj", "src/Library/Bootstrap/Bootstrap.csproj", "tests/Unit/Unit.csproj"]);
            SolutionFiles.Add(root, "Shop.sln", ["src/Core/Core.csproj"]);

            var text = File.ReadAllText(solution);
            text.Should().StartWith("Microsoft Visual Studio Solution File, Format Version 12.00")
                .And.Contain("Debug|Any CPU").And.Contain("Release|x86")
                .And.Contain("\"src\\Library\\Bootstrap\\Bootstrap.csproj\"").And.NotContain("src/Library");
            SolutionProjects.List(solution).Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
                .Should().BeEquivalentTo(["build/_build.csproj", "src/Core/Core.csproj", "src/Library/Bootstrap/Bootstrap.csproj", "tests/Unit/Unit.csproj"]);
            Folders(text).Should().BeEquivalentTo(["src", "Library", "tests"]);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public void Add_ToAnSlnx_KeepsItsFormat()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-solution-files-").FullName;
        try
        {
            var solution = Path.Combine(root, "Shop.slnx");
            File.WriteAllText(solution, "<Solution />\n");

            SolutionFiles.Add(root, "Shop.slnx", ["src/Core/Core.csproj"]);

            File.ReadAllText(solution).Should().Contain("<Folder Name=\"/src/\">").And.Contain("<Project Path=\"src/Core/Core.csproj\" />");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public void Create_GivenAnExistingSolution_Throws()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-solution-files-").FullName;
        try
        {
            SolutionFiles.Create(root, "Shop");

            FluentActions.Invoking(() => SolutionFiles.Create(root, "Shop")).Should().Throw<IOException>();
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static IEnumerable<string> Folders(string solution) =>
        System.Text.RegularExpressions.Regex.Matches(solution, "Project\\(\"\\{2150E333-8FDC-42A3-9474-1A3956D46DE8\\}\"\\) = \"([^\"]+)\"")
            .Select(match => match.Groups[1].Value);
}
