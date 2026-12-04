using Microsoft.VisualStudio.SolutionPersistence;
using Microsoft.VisualStudio.SolutionPersistence.Model;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace Anarchy.Toolkit.Automation.Helpers.Solutions;

/// <summary>
/// Creates solutions and adds projects to them in process, with the same library and folder rules as <c>dotnet new sln</c>
/// and <c>dotnet sln add</c>, so scaffolding starts no <c>dotnet</c> process.
/// </summary>
public static class SolutionFiles
{
    /// <summary>Creates an empty <c>.sln</c> named <paramref name="name"/> in <paramref name="root"/>, with the Debug and Release configurations.</summary>
    /// <exception cref="System.IO.IOException">Thrown when the solution already exists.</exception>
    /// <param name="root">The solution directory.</param>
    /// <param name="name">The solution name, without the extension.</param>
    /// <returns>The solution path.</returns>
    public static string Create(string root, string name)
    {
        var path = Path.Combine(root, name + ".sln");
        if (File.Exists(path))
        {
            throw new IOException($"The solution '{path}' already exists.");
        }

        var solution = new SolutionModel();
        solution.VisualStudioProperties.OpenWith = "Visual Studio Version 17";
        solution.VisualStudioProperties.Version = new Version("17.0.31903.59");
        solution.VisualStudioProperties.MinimumVersion = new Version("10.0.40219.1");
        solution.AddBuildType("Debug");
        solution.AddBuildType("Release");
        solution.AddPlatform("Any CPU");
        solution.AddPlatform("x64");
        solution.AddPlatform("x86");
        Save(path, solution);
        return path;
    }

    /// <summary>
    /// Adds the <paramref name="projects"/> missing from the solution. Unless <paramref name="inRoot"/>, each project is
    /// placed in solution folders mirroring its directory, without the project's own folder when it is named after the
    /// project (<c>src/Core/Core.csproj</c> goes under <c>src</c>), as <c>dotnet sln add</c> does.
    /// </summary>
    /// <param name="root">The directory <paramref name="solutionFile"/> and <paramref name="projects"/> are relative to.</param>
    /// <param name="solutionFile">The <c>.sln</c> or <c>.slnx</c> file.</param>
    /// <param name="projects">The project files to add.</param>
    /// <param name="inRoot">Whether to add the projects at the solution root instead of in folders.</param>
    /// <param name="includeInBuild">
    /// Whether building the solution builds the projects; when <see langword="false"/>, no solution configuration builds
    /// them (no <c>Build.0</c> entries in a <c>.sln</c>, <c>&lt;Build Project="false" /&gt;</c> in a <c>.slnx</c>).
    /// Projects already in the solution are left as they are.
    /// </param>
    public static void Add(string root, string solutionFile, IEnumerable<string> projects, bool inRoot = false, bool includeInBuild = true)
    {
        var path = Path.GetFullPath(solutionFile, root);
        var directory = Path.GetDirectoryName(path)!;
        var solution = Open(path);
        if (!includeInBuild)
        {
            // Rules on a solution with only implicit configurations (a minimal .slnx) are dropped when saving; the
            // implicit defaults are made explicit in the model, and the writer still omits them from the file.
            if (solution.BuildTypes.Count == 0)
            {
                foreach (var buildType in new[] { "Debug", "Release" })
                {
                    solution.AddBuildType(buildType);
                }
            }

            if (solution.Platforms.Count == 0)
            {
                solution.AddPlatform("Any CPU");
            }
        }
        foreach (var project in projects)
        {
            // Native separators, like dotnet sln add: the serializers only translate them on non-Windows hosts.
            var native = Path.GetRelativePath(directory, Path.GetFullPath(project, root));
            var relative = native.Replace('\\', '/');
            if (solution.SolutionProjects.Any(existing => string.Equals(existing.FilePath.Replace('\\', '/'), relative, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var added = solution.AddProject(native, null, inRoot ? null : Folder(solution, relative));
            // Empty build type and platform apply the rule to every solution configuration.
            if (!includeInBuild)
            {
                added.AddProjectConfigurationRule(new ConfigurationRule(BuildDimension.Build, "", "", "false"));
            }
        }
        Save(path, solution);
    }

    private static SolutionFolderModel? Folder(SolutionModel solution, string project)
    {
        var segments = project.Split('/')[..^1].Where(segment => segment is not ("" or "." or "..")).ToList();
        if (segments.Count > 0 && string.Equals(segments[^1], Path.GetFileNameWithoutExtension(project), StringComparison.OrdinalIgnoreCase))
        {
            segments.RemoveAt(segments.Count - 1);
        }

        if (segments.Count == 0)
        {
            return null;
        }

        var folder = "/" + string.Join('/', segments) + "/";
        return solution.FindFolder(folder) ?? solution.AddFolder(folder);
    }

    private static SolutionModel Open(string path) =>
        Serializer(path).OpenAsync(path, CancellationToken.None).GetAwaiter().GetResult();

    private static void Save(string path, SolutionModel solution) =>
        Serializer(path).SaveAsync(path, solution, CancellationToken.None).GetAwaiter().GetResult();

    private static ISolutionSerializer Serializer(string path) =>
        SolutionSerializers.GetSerializerByMoniker(path) ?? throw new InvalidOperationException($"'{path}' is not a .sln or .slnx solution.");
}
