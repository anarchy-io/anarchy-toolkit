using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Builds;
using Anarchy.Toolkit.Automation.Helpers.Files;
using Anarchy.Toolkit.Automation.Helpers.Packages;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using System.Reflection;
using System.Security;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>Plans and wires generated web DI tests into an existing test project.</summary>
public static class DependencyInjectionTestProject
{
    /// <summary>The xUnit runner used by generated tests.</summary>
    public const string XunitPackage = "xunit.v3";
    /// <summary>The MVC testing package, directly referenced for its content-root build targets.</summary>
    public const string MvcTestingPackage = "Microsoft.AspNetCore.Mvc.Testing";
    private static readonly string[] Packages = [TestTemplates.TestingWebPackage, XunitPackage, MvcTestingPackage];

    /// <summary>Finds the preferred existing integration or end-to-end project, respecting configured roots and aliases.</summary>
    public static string? Find(string root)
    {
        var parameters = BuildEngineParameters.Read(root);
        var preferences = AutomationPreferences.Read(root);
        var solution = BuildEngineParameters.GetString(parameters, "Solution");
        var projects = solution is null ? [] : SolutionProjects.List(Path.GetFullPath(solution, root));
        var configuredRoot = BuildEngineParameters.GetString(parameters, "TestsRoot") ?? preferences.Get<string>("build.testsRoot") ?? "tests";
        var testsRoot = configuredRoot.Replace('\\', '/').TrimEnd('/');
        if (string.IsNullOrWhiteSpace(testsRoot) || Path.IsPathRooted(configuredRoot) || testsRoot.Split('/').Any(part => part is ".." or "."))
        {
            throw new InvalidTestRootException(configuredRoot);
        }

        var aliasesNode = parameters.FirstOrDefault(pair => string.Equals(pair.Key, "TestKindAliases", StringComparison.OrdinalIgnoreCase)).Value;
        var aliases = aliasesNode switch
        {
            JsonArray array => array.Select(value => value is JsonValue json && json.TryGetValue<string>(out var text) ? text : throw new InvalidTestAliasesException()).ToArray(),
            null => preferences.Get<string[]>("tests.kindAliases") ?? [],
            _ => throw new InvalidTestAliasesException()
        };
        if (aliases.Any(alias => alias.Split('=', 2, StringSplitOptions.TrimEntries) is not [{ Length: > 0 }, { Length: > 0 }]))
        {
            throw new InvalidTestAliasesException();
        }

        foreach (var kind in new[] { "Integration", "EndToEnd" })
        {
            var names = aliases.Select(entry => entry.Split('=', 2, StringSplitOptions.TrimEntries))
                .Where(parts => parts.Length == 2 && string.Equals(parts[0], kind, StringComparison.OrdinalIgnoreCase))
                .Select(parts => parts[1]).Append(kind).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                if (!NameRules.IsValidSolutionName(name))
                {
                    throw new InvalidTestAliasException(name);
                }

                var directory = Path.Combine(testsRoot, name);
                var project = Path.Combine(root, directory, name + ".csproj");
                if (File.Exists(project) && projects.Any(path => PathEquals(path, project)))
                {
                    ValidateInside(root, project);
                    return directory.Replace('\\', '/');
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Checks the destination and project before any writes. Existing identical generated tests are a no-op; an
    /// existing different test or incompatible test project is reported instead of being overwritten.
    /// </summary>
    public static void Preflight(string root, string testDirectory, string testProject, SolutionLayout layout, ApplicationSpec app,
        string solutionNamespace, ToolkitPackageVersions versions)
    {
        if (!app.IsWebHost)
        {
            return;
        }

        ValidateInside(root, testProject);
        foreach (var (file, content) in DependencyInjectionTestTemplates.Render(layout, app, solutionNamespace, testDirectory))
        {
            var path = Path.Combine(root, testDirectory, file);
            ValidateInside(root, path);
            for (var parent = Path.GetDirectoryName(path); parent is not null && !PathEquals(parent, root); parent = Path.GetDirectoryName(parent))
            {
                if (File.Exists(parent))
                {
                    throw new DependencyInjectionTestConflictException(parent);
                }
            }

            if (Directory.Exists(path) || (File.Exists(path) && File.ReadAllText(path) != content))
            {
                throw new DependencyInjectionTestConflictException(path);
            }
        }
        foreach (var package in Packages)
        {
            _ = PackageVersion(package, versions);
        }

        if (File.Exists(testProject))
        {
            ValidateProject(testProject);
        }
    }

    /// <summary>Adds missing dependencies and the application reference, then creates the generated test.</summary>
    public static void Ensure(string root, string testDirectory, string testProject, SolutionLayout layout, ApplicationSpec app,
        string solutionNamespace, ToolkitPackageVersions versions)
    {
        if (!app.IsWebHost)
        {
            return;
        }

        Preflight(root, testDirectory, testProject, layout, app, solutionNamespace, versions);
        var text = File.ReadAllText(testProject);
        var document = ParseProject(testProject, text);
        var packageIds = PackageIds(testProject, document);
        var central = CentralPackages.Find(Path.GetDirectoryName(testProject)!);
        var additions = new List<string>();
        foreach (var package in Packages)
        {
            if (packageIds.Contains(package))
            {
                continue;
            }

            var version = PackageVersion(package, versions);
            if (central is not null)
            {
                CentralPackages.Ensure(central, package, version);
            }

            additions.Add("    " + ApplicationTemplates.PackageReference(package, central is null ? version : null));
        }
        var projectPath = Path.GetFullPath(Path.Combine(root, layout.ProjectPath(app)));
        var directory = Path.GetDirectoryName(testProject)!;
        var referenced = document.Descendants().Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(value => !string.IsNullOrEmpty(value) && !value.Contains('$'))
            .Select(value => Path.GetFullPath(value!.Replace('\\', Path.DirectorySeparatorChar), directory));
        if (!referenced.Any(path => PathEquals(path, projectPath)))
        {
            additions.Add($"    <ProjectReference Include=\"{SecurityElement.Escape(Path.GetRelativePath(directory, projectPath).Replace('/', '\\'))}\" />");
        }

        var properties = document.Descendants().Where(element => element.Name.LocalName is "OutputType" or "IsTestProject" or "IsPackable")
            .Select(element => element.Name.LocalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var settings = new List<string>();
        if (!properties.Contains("OutputType"))
        {
            settings.Add("    <OutputType>Exe</OutputType>");
        }

        if (!properties.Contains("IsTestProject"))
        {
            settings.Add("    <IsTestProject>true</IsTestProject>");
        }

        if (!properties.Contains("IsPackable"))
        {
            settings.Add("    <IsPackable>false</IsPackable>");
        }

        if (settings.Count > 0 || additions.Count > 0)
        {
            var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var block = (settings.Count == 0 ? "" : "  <PropertyGroup>\n" + string.Join("\n", settings) + "\n  </PropertyGroup>\n\n") +
                        (additions.Count == 0 ? "" : "  <ItemGroup>\n" + string.Join("\n", additions) + "\n  </ItemGroup>\n\n");
            var close = text.LastIndexOf("</Project>", StringComparison.Ordinal);
            File.WriteAllText(testProject, text.Insert(close, block.ReplaceLineEndings(newline)));
        }
        foreach (var (file, content) in DependencyInjectionTestTemplates.Render(layout, app, solutionNamespace, testDirectory))
        {
            var path = Path.Combine(root, testDirectory, file);
            if (!File.Exists(path))
            {
                FileHelper.WriteNewText(path, content);
            }
        }
    }

    private static void ValidateProject(string project)
    {
        var text = File.ReadAllText(project);
        var document = ParseProject(project, text);
        if (document.Root?.Name.LocalName != "Project" || !text.Contains("</Project>", StringComparison.Ordinal))
        {
            throw new UnsafeTestProjectException(project);
        }

        foreach (var element in document.Descendants().Where(element => element.Name.LocalName is "OutputType" or "IsTestProject"))
        {
            var expected = element.Name.LocalName == "OutputType" ? "Exe" : "true";
            if (element.AncestorsAndSelf().Any(node => node.Attribute("Condition") is not null) ||
                !string.Equals(element.Value.Trim(), expected, StringComparison.OrdinalIgnoreCase))
            {
                throw new IncompatibleTestProjectPropertyException(project, element.Name.LocalName, element.Value);
            }
        }
        if (document.Descendants().Where(element => element.Name.LocalName == "ProjectReference")
            .Any(element => element.AncestorsAndSelf().Any(node => node.Attribute("Condition") is not null) ||
                ((string?)element.Attribute("Include")) is { } value && (value.Contains('$') || value.Contains('*'))))
        {
            throw new UnsafeTestProjectException(project);
        }

        var packages = PackageIds(project, document);
        if (packages.Any(id => id.Equals("xunit", StringComparison.OrdinalIgnoreCase) || id.StartsWith("NUnit", StringComparison.OrdinalIgnoreCase) || id.StartsWith("MSTest", StringComparison.OrdinalIgnoreCase)))
        {
            throw new IncompatibleTestFrameworkException(project);
        }
    }

    private static HashSet<string> PackageIds(string project, XDocument document)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddPackages(document);
        for (var directory = new DirectoryInfo(Path.GetDirectoryName(project)!); directory is not null; directory = directory.Parent)
        {
            var props = Path.Combine(directory.FullName, "Directory.Build.props");
            if (!File.Exists(props))
            {
                continue;
            }

            var inherited = ParseProject(props, File.ReadAllText(props));
            AddPackages(inherited);
            // MSBuild imports the nearest props only; continue upwards only if it explicitly imports another props file.
            if (!inherited.Descendants().Any(element => element.Name.LocalName == "Import" &&
                    ((string?)element.Attribute("Project"))?.Contains("Directory.Build.props", StringComparison.OrdinalIgnoreCase) == true))
            {
                break;
            }
        }
        return ids;

        void AddPackages(XDocument source)
        {
            foreach (var element in source.Descendants().Where(element => element.Name.LocalName == "PackageReference"))
            {
                var id = (string?)element.Attribute("Include");
                if (id is null)
                {
                    continue;
                }

                if (Packages.Contains(id, StringComparer.OrdinalIgnoreCase) &&
                    element.AncestorsAndSelf().Any(node => node.Attribute("Condition") is not null))
                {
                    throw new ConditionalTestPackageException(project, id);
                }

                ids.Add(id);
            }
        }
    }

    private static XDocument ParseProject(string path, string content)
    {
        try { return XDocument.Parse(content, LoadOptions.PreserveWhitespace); }
        catch (XmlException exception) { throw new UnsafeTestProjectException(path, exception); }
    }

    private static string PackageVersion(string package, ToolkitPackageVersions versions)
    {
        if (package == TestTemplates.TestingWebPackage)
        {
            return versions[package];
        }

        var key = "AnarchyGeneratedTestPackage:" + package;
        return typeof(DependencyInjectionTestProject).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                   .FirstOrDefault(attribute => attribute.Key == key && !string.IsNullOrWhiteSpace(attribute.Value))?.Value
               ?? throw new GeneratedTestPackageVersionMissingException(package);
    }

    private static void ValidateInside(string root, string path)
    {
        var physicalRoot = ResolvePhysicalPath(root);
        var physicalPath = ResolvePhysicalPath(path);
        var relative = Path.GetRelativePath(physicalRoot, physicalPath);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            throw new UnsafeTestDestinationException(path);
        }
    }

    private static string ResolvePhysicalPath(string path)
    {
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var segment in full[current.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (entry.Exists && entry.LinkTarget is not null)
            {
                current = entry.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? current;
            }
        }
        return Path.GetFullPath(current);
    }

    private static bool PathEquals(string left, string right) => string.Equals(Path.GetFullPath(left), Path.GetFullPath(right),
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
