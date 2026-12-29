using Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Files;
using Anarchy.Toolkit.Automation.Helpers.Packages;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using Anarchy.Toolkit.Core.Exceptions;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service;

/// <summary>Plans and creates the shared test project for a kind recognized by the Anarchy build.</summary>
public static class TestProjectScaffolder
{
    /// <summary>The canonical test kinds accepted by the standard Anarchy build.</summary>
    public static IReadOnlyList<string> Kinds => SolutionPlan.AllTestKinds;

    /// <summary>Resolves the configured test root and first matching <c>TestKindAliases</c> value.</summary>
    /// <exception cref="InvalidOperationException">Thrown when the kind, aliases, test root or source project are invalid, or the project already exists.</exception>
    public static TestProjectPlan Plan(string root, string kind, JsonObject parameters, AutomationPreferences preferences, string? sourceProject = null)
    {
        var canonicalKind = Kinds.FirstOrDefault(value => string.Equals(value, kind, StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidOperationException($"Test kind must be {string.Join(", ", Kinds)}.");
        var aliases = ReadAliases(parameters, preferences);
        var configuredAlias = aliases.Where(entry => string.Equals(entry.Kind, canonicalKind, StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.Alias).FirstOrDefault();
        var projectName = configuredAlias ?? canonicalKind;
        if (!NameRules.IsValidSolutionName(projectName))
        {
            throw new InvalidOperationException($"TestKindAliases contains '{projectName}', which is not a valid project-name segment.");
        }

        var testsRoot = GetString(parameters, "TestsRoot") ?? preferences.Get<string>("build.testsRoot") ?? "tests";
        var normalizedRoot = testsRoot.Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(normalizedRoot) || Path.IsPathRooted(normalizedRoot) ||
            normalizedRoot.Split('/').Any(segment => segment is ".." or "."))
        {
            throw new InvalidOperationException($"TestsRoot '{testsRoot}' must be a non-empty path inside the solution.");
        }

        var relativeDirectory = $"{normalizedRoot.TrimEnd('/')}/{projectName}";
        var relativeProject = $"{relativeDirectory}/{projectName}.csproj";
        var directory = Path.GetFullPath(relativeDirectory.Replace('/', Path.DirectorySeparatorChar), root);
        var physicalRoot = PhysicalPath.Resolve(root);
        var physicalDirectory = PhysicalPath.Resolve(Path.Combine(physicalRoot, Path.GetRelativePath(Path.GetFullPath(root), directory)));
        if (!IsWithin(root, directory))
        {
            throw new InvalidOperationException($"TestsRoot '{testsRoot}' must be inside the solution.");
        }

        if (!IsWithin(physicalRoot, physicalDirectory))
        {
            throw new TestProjectPathOutsideRootException(directory, root);
        }

        var testProjectPath = Path.Combine(directory, projectName + ".csproj");
        var testProjectExists = File.Exists(testProjectPath);
        if (File.Exists(directory) ||
            (sourceProject is null && Directory.Exists(directory)) ||
            (sourceProject is not null && !testProjectExists))
        {
            if (sourceProject is not null)
            {
                throw new TestSuiteProjectNotFoundException(relativeProject);
            }

            throw new InvalidOperationException($"{relativeDirectory} already exists.");
        }

        var existingProject = Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
                .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
                .FirstOrDefault(path => string.Equals(Path.GetFileNameWithoutExtension(path), projectName, StringComparison.OrdinalIgnoreCase) &&
                                        (!testProjectExists || !PathsEqual(path, testProjectPath)))
            : null;
        if (existingProject is not null)
        {
            throw new InvalidOperationException($"A project named {projectName} already exists at {Path.GetRelativePath(root, existingProject)}.");
        }

        var commonName = preferences.Get<string>("tests.commonProject") ?? SolutionPlan.DefaultCommonTestProject;
        if (!NameRules.IsValidSolutionName(commonName) || string.Equals(commonName, projectName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"tests.commonProject '{commonName}' cannot name the common test project.");
        }

        var commonDirectory = $"{normalizedRoot.TrimEnd('/')}/{commonName}";
        var commonProjectPath = Path.Combine(root, commonDirectory, commonName + ".csproj");
        if (!IsWithin(physicalRoot, PhysicalPath.Resolve(commonProjectPath)))
        {
            throw new TestProjectPathOutsideRootException(commonProjectPath, root);
        }

        var commonExists = File.Exists(commonProjectPath);
        if (sourceProject is not null && !commonExists)
        {
            throw new CommonTestProjectNotFoundException($"{commonDirectory}/{commonName}.csproj");
        }

        var sourceProjectPath = sourceProject is null ? null : ResolveSourceProject(root, sourceProject);
        var sourceProjectFolder = sourceProjectPath is null ? null : ProjectFolder(sourceProjectPath);
        if (sourceProjectFolder is not null &&
            !IsWithin(physicalDirectory, PhysicalPath.Resolve(Path.Combine(physicalDirectory, sourceProjectFolder))))
        {
            throw new TestProjectPathOutsideRootException(Path.Combine(directory, sourceProjectFolder), directory);
        }

        return new TestProjectPlan(canonicalKind, projectName, relativeDirectory, relativeProject, directory)
        {
            CommonProjectName = commonName,
            RelativeCommonProjectPath = $"{commonDirectory}/{commonName}.csproj",
            CommonExists = commonExists,
            TestProjectExists = testProjectExists,
            SourceProjectPath = sourceProjectPath,
            SourceProjectFolder = sourceProjectFolder
        };
    }

    /// <summary>
    /// Creates the test project and common project when needed, or adds references and a mirror folder to an existing
    /// suite when a source project is supplied; the common project references the toolkit's test kits (see <see cref="CommonPackages"/>).
    /// </summary>
    public static void Add(string root, string solutionFile, TestProjectPlan plan, bool dryRun, ToolkitPackageVersions versions,
        Action<string>? progress = null) => Add(root, solutionFile, plan, dryRun, versions, progress, null);

    /// <summary>Creates or extends a suite, also generating tests for recognized web applications in the workspace.</summary>
    public static void Add(string root, string solutionFile, TestProjectPlan plan, bool dryRun, ToolkitPackageVersions versions,
        Action<string>? progress, SolutionWorkspace? workspace)
    {
        var report = progress ?? (_ => { });
        var testProject = Path.Combine(root, plan.RelativeProjectPath);
        var existingSuite = plan.SourceProjectPath is null && workspace is not null ? DependencyInjectionTestProject.Find(root) : null;
        var applications = plan.SourceProjectPath is null && !plan.TestProjectExists && workspace is not null &&
                           plan.Kind is "Integration" or "EndToEnd"
            ? GeneratedWebApplications.Find(workspace).Where(app => existingSuite is null ||
                !DependencyInjectionTestTemplates.Render(workspace.Layout, app, workspace.Namespace, existingSuite).Keys
                    .Any(file => File.Exists(Path.Combine(root, existingSuite, file)))).ToArray()
            : [];
        var commonMainProject = workspace is null ? null : MainProjectPath(root, workspace);
        if (!plan.CommonExists && workspace is not null && commonMainProject is null)
        {
            throw new CommonMainProjectNotFoundException();
        }

        foreach (var app in applications)
        {
            DependencyInjectionTestProject.Preflight(root, plan.RelativeDirectory, testProject, workspace!.Layout, app, workspace.Namespace, versions);
        }

        var projectsToCreate = new List<string>();
        if (!plan.CommonExists)
        {
            projectsToCreate.Add(plan.RelativeCommonProjectPath);
        }

        if (!plan.TestProjectExists)
        {
            projectsToCreate.Add(plan.RelativeProjectPath);
        }

        if (dryRun)
        {
            report("Dry run: nothing is written.");
            foreach (var project in projectsToCreate)
            {
                report($"Create: {project}");
            }

            if (commonMainProject is not null && (!plan.CommonExists || !HasProjectReference(Path.Combine(root, plan.RelativeCommonProjectPath), commonMainProject)))
            {
                report($"Add reference from {plan.RelativeCommonProjectPath} to {Path.GetRelativePath(root, commonMainProject)}");
            }

            foreach (var app in applications)
            {
                report($"Create DI test for {workspace!.Layout.ProjectPath(app)} in {plan.RelativeDirectory}");
            }

            if (projectsToCreate.Count > 0)
            {
                report($"Add {string.Join(" and ", projectsToCreate)} to {Path.GetFileName(solutionFile)}");
            }

            if (plan.SourceProjectPath is { } sourceProject)
            {
                report($"Add reference from {plan.RelativeProjectPath} to {Path.GetRelativePath(root, sourceProject)}");
                report($"Create folder: {Path.Combine(plan.RelativeDirectory, plan.SourceProjectFolder!).Replace('\\', '/')}");
            }
            return;
        }

        var solutionName = SolutionNamespace.Of(root, Path.GetFileNameWithoutExtension(solutionFile));
        var commonDirectory = Path.GetDirectoryName(Path.Combine(root, plan.RelativeCommonProjectPath))!;
        if (!plan.CommonExists)
        {
            report($"Creating {plan.RelativeCommonProjectPath}");
            var central = CentralPackages.Find(commonDirectory);
            var packages = CommonPackages(root).Select(id => {
                if (central is not null)
                {
                    CentralPackages.Ensure(central, id, versions[id]);
                }

                return (id, central is null ? versions[id] : null);
            }).ToArray();
            var references = commonMainProject is null
                ? []
                : new[] { Path.GetRelativePath(commonDirectory, commonMainProject).Replace('\\', '/') };
            foreach (var (file, content) in TestTemplates.Common(plan.CommonProjectName,
                         SolutionLayout.Namespace(solutionName, Path.GetDirectoryName(plan.RelativeCommonProjectPath)!), packages, references,
                         ApplicationTemplates.InheritsBuildProperties(root)))
            {
                FileHelper.WriteNewText(Path.Combine(commonDirectory, file), content);
            }
        }

        if (!plan.TestProjectExists)
        {
            report($"Creating {plan.RelativeProjectPath}");
            WriteTestProject(root, plan, testProject, SolutionLayout.Namespace(solutionName, plan.RelativeDirectory));
            SolutionGuideFiles.RefreshReadmeMap(root);
        }

        foreach (var app in applications)
        {
            report($"Adding a DI test for {workspace!.Layout.ProjectPath(app)}");
            DependencyInjectionTestProject.Ensure(root, plan.RelativeDirectory, testProject, workspace!.Layout, app, workspace.Namespace, versions);
        }

        if (projectsToCreate.Count > 0)
        {
            report($"Adding new projects to {Path.GetFileName(solutionFile)}");
            SolutionFiles.Add(root, solutionFile, projectsToCreate);
        }

        var testProjectPath = Path.Combine(root, plan.RelativeProjectPath);
        var commonProjectPath = Path.Combine(root, plan.RelativeCommonProjectPath);
        if (commonMainProject is not null)
        {
            EnsureProjectReference(root, commonProjectPath, commonMainProject, report);
        }

        EnsureProjectReference(root, testProjectPath, commonProjectPath, report);
        if (plan.SourceProjectPath is { } source)
        {
            EnsureProjectReference(root, testProjectPath, source, report);
            var folder = Path.Combine(plan.Directory, plan.SourceProjectFolder!);
            Directory.CreateDirectory(folder);
            report($"Created folder {Path.Combine(plan.RelativeDirectory, plan.SourceProjectFolder!).Replace('\\', '/')}");
        }
    }

    private static void WriteTestProject(string root, TestProjectPlan plan, string testProject, string rootNamespace)
    {
        // Only MSBuild knows what the solution's shared props and targets give this very project, so it evaluates the
        // project without a runner of its own first.
        foreach (var (file, content) in Render([], testingPlatform: true))
        {
            FileHelper.WriteNewText(Path.Combine(plan.Directory, file), content);
        }

        var inherited = InheritedTestFramework.Evaluate(root, testProject);
        if (inherited.IsTestingPlatform)
        {
            return;
        }

        var files = inherited.IsPresent ? Render([], testingPlatform: false) : Render([XunitReference(testProject)], testingPlatform: true);
        File.WriteAllText(testProject, files[Path.GetFileName(testProject)]);

        IReadOnlyDictionary<string, string> Render(IReadOnlyList<(string Id, string? Version)> runner, bool testingPlatform) =>
            TestTemplates.TestProjectFiles(plan.Kind, plan.ProjectName, rootNamespace,
                Path.GetRelativePath(plan.Directory, Path.Combine(root, plan.RelativeCommonProjectPath)).Replace('\\', '/'), [],
                ApplicationTemplates.InheritsBuildProperties(root), runner, testingPlatform);
    }

    private static (string Id, string? Version) XunitReference(string testProject)
    {
        const string package = DependencyInjectionTestProject.XunitPackage;
        var version = DependencyInjectionTestProject.XunitVersion;
        if (CentralPackages.Find(Path.GetDirectoryName(testProject)!) is not { } central)
        {
            return (package, version);
        }

        CentralPackages.Ensure(central, package, version);
        return (package, null);
    }

    /// <summary>
    /// The test kits a new common project references: <see cref="TestTemplates.TestingPackage"/>, plus
    /// <see cref="TestTemplates.TestingWebPackage"/> when a project references a web package and
    /// <see cref="TestTemplates.TestingMockServerPackage"/> when a project's name ends in <c>MockServer</c>.
    /// </summary>
    public static IReadOnlyList<string> CommonPackages(string root)
    {
        var projects = Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
                .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
                .ToArray()
            : [];
        var packages = new List<string> { TestTemplates.TestingPackage };
        if (projects.Any(path => File.ReadAllText(path).Contains("\"Anarchy.Toolkit.Runtime.Web", StringComparison.Ordinal)))
        {
            packages.Add(TestTemplates.TestingWebPackage);
        }

        if (projects.Any(path => Path.GetFileNameWithoutExtension(path).EndsWith(TestTemplates.MockServerProject, StringComparison.Ordinal)))
        {
            packages.Add(TestTemplates.TestingMockServerPackage);
        }

        return packages;
    }

    private static string? MainProjectPath(string root, SolutionWorkspace workspace)
    {
        var layout = workspace.Layout;
        if (layout.IsSingleApplication)
        {
            var applicationProjects = Directory.Exists(Path.Combine(root, layout.Root))
                ? Directory.EnumerateFiles(Path.Combine(root, layout.Root), "*.csproj", SearchOption.AllDirectories)
                    .Where(path => !Path.GetRelativePath(Path.Combine(root, layout.Root), path).Split(Path.DirectorySeparatorChar)
                        .Any(part => part is "bin" or "obj"))
                    .Where(path => LayeringTasks.GetLayer(Path.GetFileNameWithoutExtension(path), Path.GetRelativePath(root, path), layout) == layout.ApplicationLayer)
                    .ToArray()
                : [];
            if (applicationProjects.Length == 1)
            {
                return applicationProjects[0];
            }
        }

        if (layout.LibraryLayers.LastOrDefault() is { } outermostLibrary)
        {
            var path = Path.Combine(root, layout.LibraryProjectPath(outermostLibrary));
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    private static string ResolveSourceProject(string root, string sourceProject)
    {
        if (string.IsNullOrWhiteSpace(sourceProject))
        {
            throw new EmptyArgumentException(nameof(sourceProject));
        }

        var solutionRoot = Path.GetFullPath(root);
        var sourceRoot = Path.GetFullPath("src", solutionRoot);
        var projectPath = Path.GetFullPath(sourceProject, solutionRoot);
        if (!IsWithin(sourceRoot, projectPath))
        {
            throw new SourceProjectOutsideSrcException(sourceProject);
        }

        if (!string.Equals(Path.GetExtension(projectPath), ".csproj", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidSourceProjectExtensionException(sourceProject);
        }

        if (!File.Exists(projectPath))
        {
            throw new SourceProjectNotFoundException(sourceProject);
        }

        var physicalSourceRoot = PhysicalPath.Resolve(sourceRoot);
        if (!IsWithin(PhysicalPath.Resolve(solutionRoot), physicalSourceRoot))
        {
            throw new SourceProjectOutsideSrcException(sourceProject);
        }

        var projectRelativePath = Path.GetRelativePath(sourceRoot, projectPath);
        var physicalProjectPath = PhysicalPath.Resolve(Path.Combine(physicalSourceRoot, projectRelativePath));
        if (!IsWithin(physicalSourceRoot, physicalProjectPath))
        {
            throw new SourceProjectOutsideSrcException(sourceProject);
        }

        _ = ProjectFolder(projectPath);
        return projectPath;
    }

    private static string ProjectFolder(string projectPath)
    {
        var name = Path.GetFileNameWithoutExtension(projectPath);
        var segments = name.Split('.');
        if (!NameRules.IsValidSolutionName(name) || segments.Any(segment =>
                segment.Length == 0 || segment.EndsWith(".", StringComparison.Ordinal) ||
                segment is "." or ".." || IsReservedFileName(segment) ||
                segment.Any(character => Path.GetInvalidFileNameChars().Contains(character))))
        {
            throw new UnsafeSourceProjectNameException(name);
        }

        return Path.Combine(segments);
    }

    private static bool IsReservedFileName(string name)
    {
        var stem = name.Split('.')[0];
        return stem.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
               stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
               stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
               stem.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
               (stem.Length == 4 &&
                (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
                stem[3] is >= '1' and <= '9');
    }

    private static void EnsureProjectReference(string root, string project, string referencedProject, Action<string> report)
    {
        if (HasProjectReference(project, referencedProject))
        {
            return;
        }

        report($"Adding project reference from {Path.GetRelativePath(root, project)} to {Path.GetRelativePath(root, referencedProject)}");
        AddProjectReference(project, referencedProject);
    }

    private static void AddProjectReference(string projectPath, string referencedProject)
    {
        try
        {
            var document = XDocument.Load(projectPath, LoadOptions.PreserveWhitespace);
            var root = document.Root ?? throw new InvalidTestProjectFileException(projectPath);
            var itemGroup = root.Elements().FirstOrDefault(element => element.Name.LocalName == "ItemGroup");
            var reference = new XElement(root.Name.Namespace + "ProjectReference",
                new XAttribute("Include", Path.GetRelativePath(Path.GetDirectoryName(projectPath)!, referencedProject).Replace('/', '\\')));
            if (itemGroup is null)
            {
                itemGroup = new XElement(root.Name.Namespace + "ItemGroup",
                    new XText("\n    "), reference, new XText("\n  "));
                if (root.Nodes().LastOrDefault() is XText trailing && string.IsNullOrWhiteSpace(trailing.Value))
                {
                    trailing.AddBeforeSelf(new XText("\n  "));
                    trailing.AddBeforeSelf(itemGroup);
                }
                else
                {
                    root.Add(itemGroup);
                }
            }
            else if (itemGroup.Nodes().LastOrDefault() is XText trailing && string.IsNullOrWhiteSpace(trailing.Value))
            {
                var indentation = itemGroup.Elements().FirstOrDefault()?.PreviousNode is XText existingIndent
                    ? existingIndent.Value
                    : "\n    ";
                trailing.AddBeforeSelf(new XText(indentation));
                trailing.AddBeforeSelf(reference);
            }
            else
            {
                itemGroup.Add(new XText("\n    "), reference, new XText("\n  "));
            }

            document.Save(projectPath, SaveOptions.DisableFormatting);
        }
        catch (XmlException exception)
        {
            throw new InvalidTestProjectFileException(projectPath, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new TestProjectReferenceUpdateException(projectPath, exception);
        }
    }

    private static bool HasProjectReference(string projectPath, string referencedProject)
    {
        try
        {
            var document = XDocument.Load(projectPath);
            return document.Descendants().Where(element => element.Name.LocalName == "ProjectReference")
                .Select(element => (string?)element.Attribute("Include"))
                .Where(include => !string.IsNullOrWhiteSpace(include))
                .Any(include => PathsEqual(Path.GetFullPath(include!.Replace('\\', Path.DirectorySeparatorChar), Path.GetDirectoryName(projectPath)!), referencedProject));
        }
        catch (XmlException exception)
        {
            throw new InvalidTestProjectFileException(projectPath, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new TestProjectReferenceReadException(projectPath, exception);
        }
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal);

    private static IReadOnlyList<(string Kind, string Alias)> ReadAliases(JsonObject parameters, AutomationPreferences preferences)
    {
        var configured = Find(parameters, "TestKindAliases");
        var entries = configured switch
        {
            null => preferences.Get<string[]>("tests.kindAliases") ?? [],
            JsonArray array => array.Select(value => value?.GetValue<string>() ?? throw new InvalidOperationException("TestKindAliases entries must be strings.")).ToArray(),
            _ => throw new InvalidOperationException("TestKindAliases must be an array of Kind=Alias strings.")
        };

        return entries.Select(entry => {
            var parts = entry.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts is not [{ Length: > 0 } kind, { Length: > 0 } alias])
            {
                throw new InvalidOperationException($"TestKindAliases entries must be Kind=Alias, e.g. EndToEnd=Acceptance; got '{entry}'.");
            }

            return (kind, alias);
        }).ToArray();
    }

    private static string? GetString(JsonObject parameters, string key) =>
        Find(parameters, key) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonNode? Find(JsonObject parameters, string key) =>
        parameters.FirstOrDefault(property => string.Equals(property.Key, key, StringComparison.OrdinalIgnoreCase)).Value;

    private static bool IsWithin(string root, string path)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path));
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
               !Path.IsPathRooted(relative);
    }
}

/// <summary>The resolved output paths and project name for a test kind.</summary>
/// <param name="Kind">The canonical test kind.</param>
/// <param name="ProjectName">The canonical kind or its configured alias.</param>
/// <param name="RelativeDirectory">The solution-relative test project directory.</param>
/// <param name="RelativeProjectPath">The solution-relative test project file.</param>
/// <param name="Directory">The absolute test project directory.</param>
public sealed record TestProjectPlan(
    string Kind,
    string ProjectName,
    string RelativeDirectory,
    string RelativeProjectPath,
    string Directory)
{
    /// <summary>The name of the common test project (<c>tests.commonProject</c>).</summary>
    public string CommonProjectName { get; init; } = SolutionPlan.DefaultCommonTestProject;

    /// <summary>The solution-relative common test project file.</summary>
    public string RelativeCommonProjectPath { get; init; } = $"tests/{SolutionPlan.DefaultCommonTestProject}/{SolutionPlan.DefaultCommonTestProject}.csproj";

    /// <summary>Whether the common project already exists, so only the missing project files are created.</summary>
    public bool CommonExists { get; init; }

    /// <summary>Whether the test-kind project already exists and can be extended in place.</summary>
    public bool TestProjectExists { get; init; }

    /// <summary>The validated source project to reference, if requested.</summary>
    public string? SourceProjectPath { get; init; }

    /// <summary>The mirror folder relative to the test project for the source project's test files.</summary>
    public string? SourceProjectFolder { get; init; }
}
