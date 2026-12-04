using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service;

// Only recognize the toolkit's generated project shape; arbitrary web projects can have a different host or startup.
internal static class GeneratedWebApplications
{
    public static IReadOnlyList<ApplicationSpec> Find(SolutionWorkspace workspace)
    {
        var applications = new List<ApplicationSpec>();
        var physicalRoot = ResolvePhysicalPath(workspace.Root);
        foreach (var full in SolutionProjects.List(workspace.SolutionFile))
        {
            var projectName = Path.GetFileNameWithoutExtension(full);
            foreach (var kind in new[] { ApplicationKind.Api, ApplicationKind.Ui })
            {
                var prefix = kind == ApplicationKind.Api ? "Apps.Api." : "Apps.Ui.";
                var name = workspace.Layout.Mode == LayeringMode.Prefix && projectName.StartsWith(prefix, StringComparison.Ordinal)
                    ? projectName[prefix.Length..] : projectName;
                if (!NameRules.IsValidApplicationName(name) || !workspace.Layout.Supports(kind))
                {
                    continue;
                }

                var app = new ApplicationSpec(kind, name);
                var expected = Path.Combine(workspace.Root, workspace.Layout.ProjectPath(app));
                if (!File.Exists(full) || !File.Exists(expected))
                {
                    continue;
                }

                var physicalProject = ResolvePhysicalPath(expected);
                if (!IsWithin(physicalRoot, physicalProject) || !PathsEqual(ResolvePhysicalPath(full), physicalProject))
                {
                    continue;
                }

                var project = XDocument.Load(full);
                var appNamespace = workspace.Layout.RootNamespace(app, workspace.Namespace);
                if (!project.Descendants().Any(element => element.Name.LocalName == "RootNamespace" && element.Value == appNamespace))
                {
                    continue;
                }

                var context = new ApplicationContext(app, projectName, appNamespace, null, null, null) { LayeringMode = workspace.Layout.Mode };
                var directory = Path.GetDirectoryName(full)!;
                var startup = Path.Combine(directory, "Composition", context.StartupName + ".cs");
                var entry = Path.Combine(directory, "EntryPoint.cs");
                if (!File.Exists(startup) || !File.Exists(entry))
                {
                    continue;
                }

                var startupText = File.ReadAllText(startup);
                var baseType = kind == ApplicationKind.Api ? "RestApiWebAppStartupBase<" : "UiWebAppStartupBase<";
                if (!startupText.Contains($"namespace {appNamespace}.Composition;", StringComparison.Ordinal) ||
                    !startupText.Contains($"class {context.StartupName}", StringComparison.Ordinal) ||
                    !startupText.Contains(baseType, StringComparison.Ordinal) ||
                    !File.ReadAllText(entry).Contains($"WebAppEntryPoint.Run<{context.StartupName}>", StringComparison.Ordinal))
                {
                    continue;
                }

                applications.Add(app);
                break;
            }
        }
        return applications.Distinct().ToArray();
    }

    private static string ResolvePhysicalPath(string path)
    {
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var segment in full[current.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (entry.Exists && entry.LinkTarget is not null && entry.ResolveLinkTarget(returnFinalTarget: true) is { } target)
            {
                current = ResolvePhysicalPath(target.FullName);
            }
        }
        return Path.GetFullPath(current);
    }

    private static bool IsWithin(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
               !Path.IsPathRooted(relative);
    }

    private static bool PathsEqual(string left, string right) => string.Equals(left, right,
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
