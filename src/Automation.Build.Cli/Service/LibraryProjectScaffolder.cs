using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Files;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service;

/// <summary>Plans and creates named library projects within an existing solution layer.</summary>
public static class LibraryProjectScaffolder
{
    /// <summary>Resolves the project name and path for a library in the effective solution layout.</summary>
    /// <exception cref="InvalidOperationException">Thrown when the name or layer is invalid, or the path already exists.</exception>
    public static LibraryProjectPlan Plan(SolutionWorkspace workspace, string name, string layer)
    {
        if (!NameRules.IsValidLibraryName(name))
        {
            throw new InvalidOperationException($"'{name}': {NameRules.LibraryNameHelp}");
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
        var exclusion = PlanNestedExclusion(workspace, plan, report);
        if (dryRun)
        {
            report("Dry run: nothing is written.");
            if (exclusion is not null)
            {
                report($"Exclude nested libraries from default items: {Path.GetRelativePath(workspace.Root, exclusion.Project)}");
            }

            report($"Create: {plan.RelativeProjectPath}");
            report($"Create: {plan.RelativeDirectory}/README.md");
            report($"Add {plan.RelativeProjectPath} to {Path.GetFileName(workspace.SolutionFile)}");
            return;
        }

        if (exclusion is not null)
        {
            // Publish the exclusion before creating the child, so a later failure cannot leave its items in the parent.
            exclusion.Apply();
            report($"Excluded nested libraries from default items in {Path.GetRelativePath(workspace.Root, exclusion.Project)}");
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

    private static NestedExclusion? PlanNestedExclusion(SolutionWorkspace workspace, LibraryProjectPlan plan, Action<string> report)
    {
        if (workspace.Layout.Mode != LayeringMode.Folder || !NameRules.IsValidLibraryName(plan.ProjectName))
        {
            return null;
        }

        var project = Path.GetFullPath(workspace.Layout.LibraryProjectPath(plan.Layer), workspace.Root);
        var directory = Path.GetDirectoryName(project)!;
        if (!Directory.Exists(directory) || Path.GetDirectoryName(Path.GetFullPath(plan.Directory)) != directory)
        {
            return null;
        }

        var projects = Directory.GetFiles(directory, "*.csproj");
        if (projects.Length == 0)
        {
            return null;
        }

        NestedExclusion? ManualExclusion(string reason)
        {
            report($"Review nested library exclusions in '{directory}': {reason}. " +
                   $"Exclude '{plan.ProjectName}/**/*' from the parent project's default items before building.");
            return null;
        }

        if (projects.Length != 1 || !File.Exists(project))
        {
            return ManualExclusion("the directory does not have a unique configured layer project");
        }

        var physicalRoot = PhysicalPath.Resolve(workspace.Root);
        if (PhysicalPath.Resolve(project) != Path.Combine(physicalRoot, Path.GetRelativePath(workspace.Root, project)))
        {
            return ManualExclusion("the layer project is reached through a linked path");
        }

        string text;
        Encoding encoding;
        using (var input = new StreamReader(project, new UTF8Encoding(false, true)))
        {
            text = input.ReadToEnd();
            encoding = input.CurrentEncoding;
        }

        XElement root;
        int closing;
        try
        {
            root = XDocument.Parse(text, LoadOptions.PreserveWhitespace).Root!;
            closing = root.IsEmpty ? -1 : ProjectClosingTag(text);
        }
        catch (XmlException)
        {
            return ManualExclusion("the layer project could not be parsed");
        }

        if (root.Name != "Project" || root.IsEmpty || root.Attribute("Sdk")?.Value != "Microsoft.NET.Sdk")
        {
            return ManualExclusion("the layer project is not in the expected SDK project format");
        }

        if (root.Descendants("Compile").Any(item => item.Attribute("Include") is not null))
        {
            report($"Review explicit Compile includes in '{project}' for nested libraries. Default item exclusions do not affect explicit includes.");
        }

        var earlierLibraries = Directory.EnumerateDirectories(directory).Select(path => new DirectoryInfo(path))
            .Where(child => child.LinkTarget is null && NameRules.IsValidLibraryName(child.Name) &&
                            File.Exists(Path.Combine(child.FullName, $"{child.Name}.csproj")))
            .Select(child => child.Name);
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in root.Elements("PropertyGroup").Elements("DefaultItemExcludes"))
        {
            var patterns = property.Value.Split(';', StringSplitOptions.TrimEntries);
            if (!patterns.Contains("$(DefaultItemExcludes)", StringComparer.OrdinalIgnoreCase))
            {
                existing.Clear();
            }

            if (property.Attribute("Condition") is null && property.Parent?.Attribute("Condition") is null)
            {
                existing.UnionWith(patterns.Select(pattern => pattern.Replace('\\', '/')));
            }
        }
        var missing = earlierLibraries.Append(plan.ProjectName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(name => $"{name}/**/*").Where(pattern => !existing.Contains(pattern)).ToArray();
        if (missing.Length == 0)
        {
            return null;
        }

        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var leading = closing > 0 && text[closing - 1] is not ('\r' or '\n') ? newline : "";
        var groupText = $"{leading}  <PropertyGroup>{newline}" +
                        $"    <DefaultItemExcludes>$(DefaultItemExcludes);{string.Join(';', missing)}</DefaultItemExcludes>{newline}" +
                        $"  </PropertyGroup>{newline}";
        return new NestedExclusion(project, text, text.Insert(closing, groupText), encoding);
    }

    private static int ProjectClosingTag(string text)
    {
        using var reader = XmlReader.Create(new StringReader(text));
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == 0)
            {
                var lineInfo = (IXmlLineInfo)reader;
                var line = 0;
                for (var i = 1; i < lineInfo.LineNumber; i++)
                {
                    var lineEnd = text.AsSpan(line).IndexOfAny('\r', '\n') + line;
                    line = text.AsSpan(lineEnd).StartsWith("\r\n", StringComparison.Ordinal) ? lineEnd + 2 : lineEnd + 1;
                }

                // The reader points at the name, two characters after the start of the closing tag.
                var closing = line + lineInfo.LinePosition - 3;
                return text.AsSpan(line, closing - line).Trim().IsEmpty ? line : closing;
            }
        }

        throw new InvalidOperationException("Cannot locate the Project closing tag.");
    }

    private sealed record NestedExclusion(string Project, string Original, string Updated, Encoding Encoding)
    {
        public void Apply()
        {
            var staging = Path.Combine(Path.GetDirectoryName(Project)!, $".anarchy-{Guid.NewGuid():N}.tmp");
            try
            {
                File.WriteAllText(staging, Updated, Encoding);
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(staging, File.GetUnixFileMode(Project));
                }

                if (File.ReadAllText(Project, Encoding) != Original)
                {
                    throw new IOException($"'{Project}' changed during scaffolding. Retry with the updated project.");
                }

                File.Move(staging, Project, overwrite: true);
            }
            finally
            {
                File.Delete(staging);
            }
        }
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
