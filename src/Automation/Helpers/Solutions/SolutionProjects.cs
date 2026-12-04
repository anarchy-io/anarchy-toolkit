using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Helpers.Solutions;

/// <summary>Reads the project paths listed in a solution without modifying it.</summary>
public static partial class SolutionProjects
{
    /// <summary>Returns the absolute paths listed by a <c>.sln</c> or <c>.slnx</c> file.</summary>
    public static IReadOnlyList<string> List(string solutionFile)
    {
        if (!File.Exists(solutionFile))
        {
            return [];
        }

        var solution = File.ReadAllText(solutionFile);
        var paths = solutionFile.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)
            ? XDocument.Parse(solution).Descendants().Where(element => element.Name.LocalName == "Project")
                .Select(element => (string?)element.Attribute("Path")).OfType<string>()
            : SolutionProjectPattern().Matches(solution)
                .Select(match => match.Groups["path"].Value);
        return paths.Select(path => Path.GetFullPath(path.Replace('\\', Path.DirectorySeparatorChar), Path.GetDirectoryName(solutionFile)!)).ToArray();
    }

    [GeneratedRegex("(?m)^Project\\([^\\r\\n]+?\\)\\s*=\\s*\"[^\"]+\",\\s*\"(?<path>[^\"]+\\.csproj)\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SolutionProjectPattern();
}
