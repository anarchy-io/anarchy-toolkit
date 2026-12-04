using Anarchy.Toolkit.Automation.Helpers.Solutions;
using AwesomeAssertions;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Helpers.Solutions;

public sealed partial class SolutionFilesTest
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
                .Should().BeEquivalentTo("build/_build.csproj", "src/Core/Core.csproj", "src/Library/Bootstrap/Bootstrap.csproj", "tests/Unit/Unit.csproj");
            Folders(text).Should().BeEquivalentTo("src", "Library", "tests");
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
    public void Add_GivenExclusionFromTheBuild_WritesNoBuildEntriesForTheProjectInAnSln()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-solution-files-").FullName;
        try
        {
            var solution = SolutionFiles.Create(root, "Shop");
            SolutionFiles.Add(root, "Shop.sln", ["build/_build.csproj"], inRoot: true, includeInBuild: false);
            SolutionFiles.Add(root, "Shop.sln", ["src/Core/Core.csproj"]);

            var text = File.ReadAllText(solution);
            var excluded = ProjectId(text, "_build");
            var included = ProjectId(text, "Core");
            ConfigurationLines(text, excluded).Should().NotBeEmpty()
                .And.OnlyContain(line => line.Contains(".ActiveCfg", StringComparison.Ordinal));
            ConfigurationLines(text, included).Should().Contain(line => line.Contains(".Build.0", StringComparison.Ordinal));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public void Add_GivenExclusionFromTheBuild_DisablesItsBuildInAnSlnx()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-solution-files-").FullName;
        try
        {
            var solution = Path.Combine(root, "Shop.slnx");
            File.WriteAllText(solution, "<Solution />\n");

            SolutionFiles.Add(root, "Shop.slnx", ["build/_build.csproj"], inRoot: true, includeInBuild: false);
            SolutionFiles.Add(root, "Shop.slnx", ["src/Core/Core.csproj"]);

            var text = File.ReadAllText(solution);
            text.Should().MatchRegex("<Project Path=\"build/_build.csproj\">\\s*<Build Project=\"false\" />\\s*</Project>")
                .And.Contain("<Project Path=\"src/Core/Core.csproj\" />");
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

    private static string ProjectId(string solution, string name) =>
        System.Text.RegularExpressions.Regex.Match(solution, $"= \"{name}\", \"[^\"]+\", \"(\\{{[0-9A-Fa-f-]+\\}})\"").Groups[1].Value;

    private static IEnumerable<string> ConfigurationLines(string solution, string projectId) =>
        solution.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith(projectId + ".", StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> Folders(string solution) =>
        SolutionFolderRegex().Matches(solution)
            .Select(match => match.Groups[1].Value);

    [GeneratedRegex("Project\\(\"\\{2150E333-8FDC-42A3-9474-1A3956D46DE8\\}\"\\) = \"([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex SolutionFolderRegex();
}
