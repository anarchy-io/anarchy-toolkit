using Anarchy.Toolkit.Automation.Core.Entity;
using Fallout.Solutions;

namespace Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Solutions;

/// <summary>Compatibility extensions for callers using the former namespace.</summary>
[Obsolete("Use Anarchy.Toolkit.Automation.Build.Extensions.Solutions.ProjectExtensions instead.")]
public static class ProjectExtensions
{
    /// <summary>Returns whether the project references any of the specified packages.</summary>
    /// <param name="project">The project to inspect.</param>
    /// <param name="packages">The package IDs to look for.</param>
    /// <returns>Whether a package reference matches.</returns>
    public static bool ContainsPackageReferenceToAny(this Project project, IEnumerable<string> packages) =>
        global::Anarchy.Toolkit.Automation.Build.Extensions.Solutions.ProjectExtensions.ContainsPackageReferenceToAny(project, packages);

    /// <summary>Maps the solution's projects to the inputs of the Automation checks.</summary>
    /// <param name="solution">The solution whose projects to map.</param>
    /// <param name="relativePath">Returns a project's path relative to the solution.</param>
    /// <returns>Each project's information mapped to the project it was created from.</returns>
    public static IReadOnlyDictionary<SolutionProjectInfo, Project> ToProjectInfos(this Solution solution, Func<Project, string> relativePath) =>
        global::Anarchy.Toolkit.Automation.Build.Extensions.Solutions.ProjectExtensions.ToProjectInfos(solution, relativePath);
}
