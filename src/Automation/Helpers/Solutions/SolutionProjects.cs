using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Helpers.Solutions;

/// <summary>Reads the project paths listed in a solution without modifying it.</summary>
public static class SolutionProjects
{
    /// <summary>Returns the absolute paths listed by a <c>.sln</c> or <c>.slnx</c> file.</summary>
    public static IReadOnlyList<string> List(string solutionFile)
    {
        if (!File.Exists(solutionFile)) return [];
        var solution = File.ReadAllText(solutionFile);
        var paths = solutionFile.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)
            ? XDocument.Parse(solution).Descendants().Where(element => element.Name.LocalName == "Project")
                .Select(element => (string?)element.Attribute("Path")).OfType<string>()
            : Regex.Matches(solution, "(?m)^Project\\([^\\r\\n]+?\\)\\s*=\\s*\"[^\"]+\",\\s*\"(?<path>[^\"]+\\.csproj)\"")
                .Select(match => match.Groups["path"].Value);
        return paths.Select(path => Path.GetFullPath(path.Replace('\\', Path.DirectorySeparatorChar), Path.GetDirectoryName(solutionFile)!)).ToArray();
    }
}
