using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Files;
using Anarchy.Toolkit.Automation.Helpers.Solutions;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service;

/// <summary>Plans and creates named library projects within an existing solution layer.</summary>
public static class LibraryProjectScaffolder
{
    /// <summary>Resolves the project name and path for a library in the effective solution layout.</summary>
    /// <exception cref="InvalidOperationException">Thrown when the name or layer is invalid, or the path already exists.</exception>
    public static LibraryProjectPlan Plan(SolutionWorkspace workspace, string name, string layer)
    {
        if (!NameRules.IsValidApplicationName(name))
        {
            throw new InvalidOperationException($"'{name}': {NameRules.ApplicationNameHelp}");
        }

        var libraryLayers = workspace.Layout.LibraryLayers;
        var selectedLayer = libraryLayers.FirstOrDefault(value =>
            string.Equals(value, layer, StringComparison.OrdinalIgnoreCase));
        if (selectedLayer is null)
        {
            throw new InvalidOperationException($"Layer '{layer}' is not configured. Choose one of: {string.Join(", ", libraryLayers)}.");
        }

        var projectName = workspace.Layout.Mode == LayeringMode.Prefix ? $"{workspace.Layout.LibraryPrefix}{selectedLayer}.{name}" : name;
        if (workspace.ProjectNames.Contains(projectName, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"A project named {projectName} already exists.");
        }

        var root = Normalize(workspace.Layout.Root);
        var libraryRoot = Normalize(workspace.Layout.LibraryRoot ?? $"{root}/{SolutionLayout.LibraryFolder}");
        var relativeDirectory = workspace.Layout.Mode == LayeringMode.Folder
            ? $"{libraryRoot}/{selectedLayer}/{name}"
            : $"{root}/{projectName}";
        var relativeProject = $"{relativeDirectory}/{projectName}.csproj";
        var directory = Path.Combine(workspace.Root, relativeDirectory.Replace('/', Path.DirectorySeparatorChar));
        if (Directory.Exists(directory) || File.Exists(directory) || Directory.Exists(Path.Combine(workspace.Root, relativeProject)) ||
            File.Exists(Path.Combine(workspace.Root, relativeProject)))
        {
            throw new InvalidOperationException($"{relativeDirectory} already exists.");
        }

        // A package references its layer's root package, its name ancestor; any other library the layer below.
        var layerIndex = Array.IndexOf(libraryLayers.ToArray(), selectedLayer) + (workspace.Layout.IsPackages ? 1 : 0);
        string? reference = null;
        if (layerIndex > 0)
        {
            var lowerPath = Path.Combine(workspace.Root, workspace.Layout.LibraryProjectPath(libraryLayers[layerIndex - 1])
                .Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(lowerPath))
            {
                reference = Path.GetRelativePath(directory, lowerPath).Replace('\\', '/');
            }
        }

        return new LibraryProjectPlan(projectName, relativeDirectory, relativeProject, directory, reference) { Layer = selectedLayer };
    }

    private static string Normalize(string path) => path.Replace('\\', '/').TrimEnd('/');

    /// <summary>
    /// The library's root namespace: the solution's namespace root and its directory under the layout's root, e.g.
    /// <c>Shop.Library.Core.Pricing</c>.
    /// </summary>
    public static string RootNamespace(SolutionWorkspace workspace, LibraryProjectPlan plan)
    {
        var root = Normalize(workspace.Layout.Root);
        var directory = plan.RelativeDirectory;
        if (root != "." && directory.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
        {
            directory = directory[(root.Length + 1)..];
        }

        return SolutionLayout.Namespace(workspace.Namespace, directory);
    }

    /// <summary>Creates a planned library and adds it to the solution, or reports it without writing in dry-run mode.</summary>
    public static void Add(SolutionWorkspace workspace, LibraryProjectPlan plan, bool dryRun, Action<string>? progress = null)
    {
        var report = progress ?? (_ => { });
        if (dryRun)
        {
            report("Dry run: nothing is written.");
            report($"Create: {plan.RelativeProjectPath}");
            report($"Create: {plan.RelativeDirectory}/README.md");
            report($"Add {plan.RelativeProjectPath} to {Path.GetFileName(workspace.SolutionFile)}");
            return;
        }

        report($"Creating {plan.RelativeProjectPath}");
        var packages = workspace.Layout.IsPackages;
        FileHelper.WriteNewText(Path.Combine(plan.Directory, Path.GetFileName(plan.RelativeProjectPath)),
            ApplicationTemplates.Library(plan.LowerLayerReference, RootNamespace(workspace, plan), null,
                packages ? ApplicationTemplates.InitialPackageVersion : null, ApplicationTemplates.InheritsBuildProperties(workspace.Root)));
        FileHelper.WriteNewText(Path.Combine(plan.Directory, "README.md"),
            ApplicationTemplates.LibraryReadme(plan.ProjectName, plan.Layer, workspace.Layout.Layers));
        if (packages)
        {
            FileHelper.WriteNewText(Path.Combine(plan.Directory, "RELEASE-NOTES.md"), ApplicationTemplates.ReleaseNotes());
        }

        report($"Adding it to {Path.GetFileName(workspace.SolutionFile)}");
        SolutionFiles.Add(workspace.Root, workspace.SolutionFile, [plan.RelativeProjectPath]);
    }
}

/// <summary>The resolved output paths and lower-layer dependency of a named library project.</summary>
/// <param name="ProjectName">The project and assembly name.</param>
/// <param name="RelativeDirectory">The solution-relative project directory.</param>
/// <param name="RelativeProjectPath">The solution-relative project file.</param>
/// <param name="Directory">The absolute project directory.</param>
/// <param name="LowerLayerReference">The project reference to the configured lower layer, if it exists.</param>
public sealed record LibraryProjectPlan(
    string ProjectName,
    string RelativeDirectory,
    string RelativeProjectPath,
    string Directory,
    string? LowerLayerReference)
{
    /// <summary>The layer the library belongs to.</summary>
    public string Layer { get; init; } = "";
}
