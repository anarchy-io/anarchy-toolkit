using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Service.Preset;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Builds;
using Anarchy.Toolkit.Automation.Helpers.Files;
using Anarchy.Toolkit.Automation.Helpers.Packages;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using System.Reflection;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Bootstraps a whole solution into an empty directory: the Anarchy build host (<c>build/_build.csproj</c>, where the
/// solution customizes its automation), the standard scaffold, a library project per layer but <c>Apps</c>, the planned
/// applications and test projects, all added to the solution, with the solution-level files under a
/// <c>solution items</c> folder. No <c>samples</c> folder is created. Test projects reference a shared, non-executable
/// common test project; a mock server host can be added to <c>tests/MockServer</c>; and the applications can share
/// one <c>AppSettings</c> (later scaffolds detect it from <c>Directory.Build.props</c>; the
/// <c>scaffolding.appSettings</c> preference is saved too when preferences are saved). Preferences are saved only when
/// the caller explicitly requests it. Generated namespaces start with <see cref="SolutionPlan.Namespace"/>.
/// Package versions are always managed centrally, in the root <c>Directory.Packages.props</c>. The solution lints with
/// the Sonar analyzers, configured by the root <c>SonarLint.xml</c> and kept out of compiler builds.
/// </summary>
/// <example>
/// <code language="csharp">
/// var plan = new SolutionPlan("Shop", "/work/shop", SolutionLayout.Default,
///     [new ApplicationSpec(ApplicationKind.Api, "Orders")]);
/// if (SolutionBootstrapper.Validate(plan) is { } error) Console.Error.WriteLine(error);
/// else SolutionBootstrapper.Create(plan, versions, Console.WriteLine);
/// </code>
/// </example>
public static class SolutionBootstrapper
{
    /// <summary>
    /// The solution-level files and directories listed in the <see cref="SolutionItems.FolderName"/> solution folder,
    /// when they exist.
    /// </summary>
    public static IReadOnlyList<string> SolutionItemPaths { get; } = [
        "scripts", "Makefile", AutomationPreferences.FileName, "global.json", "nuget.config", "Directory.Build.props",
        CentralPackages.FileName, ".editorconfig", "SonarLint.xml"
    ];

    /// <summary>
    /// Why <paramref name="directory"/> cannot receive a new solution, or null if it can.
    /// </summary>
    /// <param name="directory">The directory to check; it must be missing or empty.</param>
    /// <returns>An error message, or <see langword="null"/>.</returns>
    public static string? ValidateRootDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return "Enter a directory.";
        }

        try
        {
            return FileHelper.IsMissingOrEmptyDirectory(Path.GetFullPath(directory))
                ? null
                : "The directory must be empty or not yet exist.";
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            return $"Invalid directory: {exception.Message}";
        }
    }

    /// <summary>
    /// Why the plan cannot be created, or null if it can.
    /// </summary>
    /// <remarks>
    /// Checks the solution name, the layers, the layout's folders (see <see cref="LayeringConfiguration.Validate"/>),
    /// every application and the root directory, in that order.
    /// </remarks>
    /// <param name="plan">The plan to check.</param>
    /// <returns>The first error message, or <see langword="null"/>.</returns>
    public static string? Validate(SolutionPlan plan)
    {
        if (!NameRules.IsValidSolutionName(plan.Name))
        {
            return NameRules.SolutionNameHelp;
        }

        if (plan.RootNamespace is not null && !NameRules.IsValidNamespace(plan.RootNamespace))
        {
            return "The root namespace must be a dotted C# namespace, such as Acme.Orders.";
        }

        if (plan.NamespacePrefix is not null && !NameRules.IsValidNamespace(plan.NamespacePrefix))
        {
            return "The namespace prefix must be a dotted C# namespace, such as Acme.";
        }

        if (NameRules.ValidateLayers(plan.Layout.Layers) is { } layers)
        {
            return layers;
        }

        if (LayeringConfiguration.Validate(plan.Layout) is [var layout, ..])
        {
            return $"Invalid layering configuration: {layout}.";
        }

        if (plan.TestKinds.FirstOrDefault(kind => !SolutionPlan.AllTestKinds.Contains(kind, StringComparer.Ordinal)) is { } test)
        {
            return $"Unknown test kind '{test}': use {string.Join(", ", SolutionPlan.AllTestKinds)}.";
        }

        if (!NameRules.IsValidSolutionName(plan.CommonTestProject) ||
            SolutionPlan.AllTestKinds.Append(TestTemplates.MockServerProject).Contains(plan.CommonTestProject, StringComparer.OrdinalIgnoreCase))
        {
            return $"'{plan.CommonTestProject}' cannot name the common test project.";
        }

        if (plan.SharedAppSettings && !plan.Layout.SupportsSharedAppSettings)
        {
            return $"Shared settings need separate {SolutionLayout.InfrastructureLayer} and {SolutionLayout.BootstrapLayer} libraries.";
        }

        if (plan.TestKinds.Count > 0 && plan.Layout.LibraryLayers.Count == 0 && plan.Applications.Count == 0)
        {
            return "Test projects need at least one application or library project to reference from tests/Common.";
        }

        var taken = plan.Layout.Layers.ToList();
        foreach (var app in plan.Applications)
        {
            if (ApplicationScaffolder.Validate(plan.Layout, app, taken) is { } error)
            {
                return error;
            }

            taken.Add(plan.Layout.ProjectName(app));
        }
        return ValidateRootDirectory(plan.RootDirectory);
    }

    /// <summary>
    /// Creates the planned solution, reporting each step to <paramref name="progress"/>.
    /// </summary>
    /// <param name="plan">The solution to create.</param>
    /// <param name="versions">The toolkit package versions, pinned in <c>Directory.Packages.props</c>.</param>
    /// <param name="progress">Receives progress messages; <see langword="null"/> discards them.</param>
    /// <exception cref="System.InvalidOperationException">Thrown when the plan is invalid (see <see cref="Validate"/>) or a <c>dotnet</c> command fails.</exception>
    public static void Create(SolutionPlan plan, ToolkitPackageVersions versions, Action<string>? progress = null)
    {
        if (Validate(plan) is { } error)
        {
            throw new InvalidOperationException(error);
        }

        var report = progress ?? (_ => { });
        var root = Path.GetFullPath(plan.RootDirectory);
        var layout = plan.Layout;
        var hasTests = plan.TestKinds.Count > 0;
        var commonPackages = new List<string> { TestTemplates.TestingPackage };
        if (plan.Applications.Any(app => app.IsWebHost))
        {
            commonPackages.Add(TestTemplates.TestingWebPackage);
        }

        if (plan.MockServer)
        {
            commonPackages.Add(TestTemplates.TestingMockServerPackage);
        }

        var preferences = AutomationPreferences.Parse("{}").WithEdits(PresetCatalog.Preferences(plan.Presets));
        var extras = PresetCatalog.Extras(preferences, plan.Presets);
        var heartbeat = extras.Heartbeat;
        var presetBuild = PresetCatalog.Build(plan.Presets);
        if (layout.IsPackages)
        {
            presetBuild = presetBuild with { Interfaces = [PackageHierarchyBuild, .. presetBuild.Interfaces.Where(type => type != PackageHierarchyBuild)] };
        }

        var packageVersions = plan.Applications.Select(app => app with { Heartbeat = app.Kind == ApplicationKind.Job && heartbeat })
            .SelectMany(app => app.PackageIds).Append(ToolkitPackageVersions.AutomationBuild)
            .Concat(plan.SharedAppSettings ? [SharedAppSettingsTemplates.PackageId] : [])
            .Concat(hasTests ? commonPackages : [])
            .Concat(plan.MockServer ? [TestTemplates.MockServerPackage] : [])
            .Distinct().ToDictionary(id => id, id => versions[id]);
        if (hasTests)
        {
            packageVersions[DependencyInjectionTestProject.XunitPackage] = DependencyInjectionTestProject.XunitVersion;
        }

        foreach (var package in plan.Applications.SelectMany(app => extras.PackagesFor(app.Kind))
                     .Concat(plan.SharedAppSettings && extras.Modules.Lines.Count > 0 ? LibraryPackages(extras) : [])
                     .Concat(presetBuild.Packages))
        {
            packageVersions[package.Id] = package.Version;
        }

        packageVersions[SonarPackage] = LintingPackageVersion(SonarPackage);

        var overwritten = PresetCatalog.OverwrittenFiles(plan.Presets).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scaffold = new ScaffoldOptions
        {
            Items = plan.AgentSkills ? "all,skills" : null,
            Exclude = string.Join(',', MakeTargetFiles.Excluded(layout.IsPackages).Prepend("core,samples")
                .Concat(BoilerplateCatalog.UnusedCompanions(overwritten.Contains).Keys))
        };
        if (plan.Presets.Count > 0)
        {
            var packaged = BoilerplateCatalog.List();
            var selection = new ScaffoldSelection(packaged, scaffold);
            PresetCatalog.ValidateCopies(root, plan.Presets, packaged.Where(selection.Includes).Concat([
                CentralPackages.FileName, "build/_build.csproj", "build/Build.cs", "build/README.md", $"{plan.Name}.sln",
                "Directory.Build.props", "tests/.gitkeep", "docs/.gitkeep", Path.GetRelativePath(root, BuildEngineParameters.PathOf(root))
            ]));
        }

        report("Creating the central package versions");
        FileHelper.WriteNewText(Path.Combine(root, CentralPackages.FileName), CentralPackages.Render(packageVersions));

        report("Creating the build host");
        BuildHostScaffolder.Create(root, null, plan.Namespace, presetBuild);

        report("Installing the scaffold and creating the solution");
        SolutionScaffolder.Create(root, plan.Name, scaffold);
        if (plan.Presets.Count > 0)
        {
            report($"Applying the presets {string.Join(", ", plan.Presets.Select(preset => preset.Id))}");
            var nugetConfig = FileHelper.ExistingEntryPath(root, "nuget.config");
            if (File.Exists(nugetConfig))
            {
                File.WriteAllText(nugetConfig, NuGetConfigSources.Add(File.ReadAllText(nugetConfig), plan.Presets.SelectMany(preset => preset.Sources)));
            }

            PresetCatalog.CopyFiles(root, plan.Presets, report);
            var current = AutomationPreferences.Read(root);
            var edits = new Dictionary<string, string?>(PresetCatalog.Preferences(plan.Presets), StringComparer.Ordinal);
            var existing = edits.TryGetValue(BoilerplateSync.PreservePreference, out var set) && set is not null
                ? System.Text.Json.JsonSerializer.Deserialize<string[]>(set)
                : current.Get<string[]>(BoilerplateSync.PreservePreference);
            if (PresetCatalog.Preserved(existing, plan.Presets) is { } preserved)
            {
                edits[BoilerplateSync.PreservePreference] = System.Text.Json.JsonSerializer.Serialize(preserved);
            }

            var saved = current.WithEdits(edits);
            saved = saved.WithPresets(plan.PresetReferences);
            saved.Save(root);
            if (plan.AgentSkills)
            {
                PresetCatalog.InstallSkills(Path.Combine(root, AgentSkillTasks.DefaultDirectory), plan.Presets, report);
            }
        }
        if (plan.SavePreferences && (plan.RootNamespace is not null || plan.NamespacePrefix is not null))
        {
            var edits = new Dictionary<string, string?>();
            if (plan.RootNamespace is not null)
            {
                edits[SolutionNamespace.RootPreference] = JsonValue.Create(plan.RootNamespace).ToJsonString();
            }

            if (plan.NamespacePrefix is not null)
            {
                edits[SolutionNamespace.PrefixPreference] = JsonValue.Create(plan.NamespacePrefix).ToJsonString();
            }

            AutomationPreferences.Read(root).WithEdits(edits).Save(root);
        }
        report("Linting with the Sonar analyzers through Directory.Build.props and SonarLint.xml");
        InsertIntoDirectoryBuildProps(root, TemplateFiles.Render("Solution/SonarProps.xml"));

        report($"Creating the {string.Join(", ", layout.LibraryLayers)} libraries");
        var shared = plan.SharedAppSettings
            ? new SharedAppSettings(layout.LibraryNamespace(SolutionLayout.InfrastructureLayer, plan.Namespace),
                layout.LibraryNamespace(SolutionLayout.BootstrapLayer, plan.Namespace))
            : null;
        var withAuth = RequiresAuthService(plan);
        var composeInLibrary = shared is not null && extras.Modules.Lines.Count > 0;
        if (composeInLibrary)
        {
            extras = extras with { ModulesInLibrary = true, LibraryCompositionNamespace = $"{shared!.BootstrapNamespace}.DependencyInjection" };
        }

        string? lower = null;
        foreach (var layer in layout.LibraryLayers)
        {
            var path = Path.Combine(root, layout.LibraryProjectPath(layer));
            var directory = Path.GetDirectoryName(path)!;
            var reference = lower is null ? null : Path.GetRelativePath(directory, lower).Replace('\\', '/');
            var files = shared is null ? null : SharedLibraryFiles(shared, layer, withAuth, composeInLibrary, extras);
            var libraryPackages = files is null
                ? null
                : SharedLibraryPackages(layer == SolutionLayout.BootstrapLayer && composeInLibrary, extras);
            FileHelper.WriteNewText(path, ApplicationTemplates.Library(reference, layout.LibraryNamespace(layer, plan.Namespace), libraryPackages,
                layout.IsPackages ? ApplicationTemplates.InitialPackageVersion : null, inheritBuildProperties: true));
            FileHelper.WriteNewText(Path.Combine(directory, "README.md"),
                ApplicationTemplates.LibraryReadme(Path.GetFileNameWithoutExtension(path), layer, layout.Layers));
            if (layout.IsPackages)
            {
                FileHelper.WriteNewText(Path.Combine(directory, "RELEASE-NOTES.md"), ApplicationTemplates.ReleaseNotes());
            }

            foreach (var (file, content) in files ?? new Dictionary<string, string>())
            {
                FileHelper.WriteNewText(Path.Combine(directory, file), content);
            }

            lower = path;
        }

        if (layout.IsPackages)
        {
            report("Packing each package's RELEASE-NOTES.md through Directory.Build.props");
            InsertIntoDirectoryBuildProps(root, TemplateFiles.Render("Solution/PackageProps.xml"));
        }

        if (shared is not null)
        {
            report("Sharing the settings through Directory.Build.props and .anarchy-toolkit.json");
            InsertIntoDirectoryBuildProps(root, SharedAppSettingsTemplates.DirectoryBuildProps(layout));
            if (plan.SavePreferences)
            {
                AutomationPreferences.Read(root)
                    .With(ApplicationScaffolder.SharedSettingsPreference, $"\"{ApplicationScaffolder.SharedSettingsValue}\"")
                    .Save(root);
            }
        }

        var ports = plan.Ports;
        foreach (var app in plan.Applications)
        {
            report($"Creating {layout.ProjectPath(app)}");
            ApplicationScaffolder.Create(root, layout, app, versions, ports.TryGetValue(app, out var port) ? port : null,
                plan.Namespace, shared, extras);
        }

        var tests = new List<string>();
        if (hasTests)
        {
            var common = SolutionPlan.TestProjectPath(plan.CommonTestProject);
            report($"Creating {common}");
            // Shared test resources always see the primary application in a single-app solution, or the outermost
            // shared library in a monorepo. If a single-app bootstrap has no application yet, use its outermost library.
            var mainProject = MainProjectPath(layout, plan.Applications);
            var projectReferences = mainProject is null
                ? []
                : new[] { Path.GetRelativePath(Path.Combine(root, "tests", plan.CommonTestProject), Path.Combine(root, mainProject)).Replace('\\', '/') };
            foreach (var (file, content) in TestTemplates.Common(plan.CommonTestProject, SolutionLayout.Namespace(plan.Namespace, $"tests/{plan.CommonTestProject}"),
                         commonPackages.Select(id => (id, (string?)null)), projectReferences, inheritBuildProperties: true))
            {
                FileHelper.WriteNewText(Path.Combine(root, "tests", plan.CommonTestProject, file), content);
            }

            tests.Add(common);
            foreach (var kind in plan.TestKinds.Distinct(StringComparer.Ordinal))
            {
                var test = SolutionPlan.TestProjectPath(kind);
                report($"Creating {test}");
                // End-to-end tests run against the mock server host, so they reference it.
                var others = plan.MockServer && kind == "EndToEnd"
                    ? new[] { $"../{TestTemplates.MockServerProject}/{TestTemplates.MockServerProject}.csproj" }
                    : [];
                foreach (var (file, content) in TestTemplates.TestProjectFiles(kind, kind, SolutionLayout.Namespace(plan.Namespace, $"tests/{kind}"),
                             $"../{plan.CommonTestProject}/{plan.CommonTestProject}.csproj", others, inheritBuildProperties: true,
                             [(DependencyInjectionTestProject.XunitPackage, null)], testingPlatform: true))
                {
                    FileHelper.WriteNewText(Path.Combine(root, "tests", kind, file), content);
                }

                tests.Add(test);
            }

            var diKind = SelectDependencyInjectionTestKind(plan.TestKinds);
            if (diKind is not null)
            {
                var testDirectory = $"tests/{diKind}";
                var testProject = Path.Combine(root, SolutionPlan.TestProjectPath(diKind));
                foreach (var app in plan.Applications.Where(app => app.IsWebHost))
                {
                    DependencyInjectionTestProject.Ensure(root, testDirectory, testProject, layout, app, plan.Namespace, versions);
                }
            }
        }
        if (plan.MockServer)
        {
            var mockServer = SolutionPlan.TestProjectPath(TestTemplates.MockServerProject);
            report($"Creating {mockServer}");
            MakeTargetFiles.Ensure(root, [MakeTargetFiles.MockServer]);
            foreach (var (file, content) in TestTemplates.MockServer(SolutionLayout.Namespace(plan.Namespace, $"tests/{TestTemplates.MockServerProject}"), null,
                         inheritBuildProperties: true))
            {
                FileHelper.WriteNewText(Path.Combine(root, "tests", TestTemplates.MockServerProject, file), content);
            }

            tests.Add(mockServer);
        }

        report("Adding the projects to the solution");
        SolutionFiles.Add(root, plan.Name + ".sln", [
            .. layout.LibraryLayers.Select(layout.LibraryProjectPath),
            .. plan.Applications.Select(layout.ProjectPath),
            .. tests
        ]);

        report($"Listing the solution items in the '{SolutionItems.FolderName}' folder");
        SolutionItems.Add(root, plan.Name + ".sln", SolutionItemPaths);

        if (plan.AgentSkills)
        {
            report("Listing the solution's make targets in the agent skills");
            MakeTargetFiles.SyncSkills(root);
            report("Adding the root AGENTS.md and README.md");
            SolutionGuideFiles.WriteIfMissing(root, plan.Name, AgentSkillTasks.DefaultDirectory, report);
        }
    }

    private const string PackageHierarchyBuild = "IPackageHierarchyBuild";

    /// <summary>The Sonar analyzer package every bootstrapped solution lints with.</summary>
    public const string SonarPackage = "SonarAnalyzer.CSharp";

    private static string LintingPackageVersion(string package)
    {
        var key = "AnarchyLintingPackage:" + package;
        return typeof(SolutionBootstrapper).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                   .FirstOrDefault(attribute => attribute.Key == key && !string.IsNullOrWhiteSpace(attribute.Value))?.Value
               ?? throw new LintingPackageVersionMissingException(package);
    }

    internal static bool RequiresAuthService(SolutionPlan plan) =>
        plan.Applications.Any(application => application.Kind is ApplicationKind.Api or ApplicationKind.Ui);

    internal static string? MainProjectPath(SolutionLayout layout, IReadOnlyList<ApplicationSpec> applications)
    {
        if (layout.IsSingleApplication && applications.FirstOrDefault() is { } application)
        {
            return layout.ProjectPath(application);
        }

        if (layout.LibraryLayers.LastOrDefault() is { } outermostLibrary)
        {
            return layout.LibraryProjectPath(outermostLibrary);
        }

        return applications.FirstOrDefault() is { } fallback ? layout.ProjectPath(fallback) : null;
    }

    internal static string? SelectDependencyInjectionTestKind(IReadOnlyCollection<string> testKinds)
    {
        if (testKinds.Contains("Integration", StringComparer.Ordinal))
        {
            return "Integration";
        }

        return testKinds.Contains("EndToEnd", StringComparer.Ordinal) ? "EndToEnd" : null;
    }

    private static IReadOnlyDictionary<string, string>? SharedLibraryFiles(SharedAppSettings shared, string layer, bool withAuth,
        bool composeInLibrary, ScaffoldExtras extras)
    {
        switch (layer)
        {
            case SolutionLayout.InfrastructureLayer:
                return SharedAppSettingsTemplates.Infrastructure(shared, withAuth);
            case SolutionLayout.BootstrapLayer when composeInLibrary:
                return new Dictionary<string, string>(SharedAppSettingsTemplates.Bootstrap(shared, withAuth))
                {
                    [ApplicationScaffolder.LibraryCompositionPath] = SharedAppSettingsTemplates.LibraryComposition(shared, extras.Modules)
                };
            case SolutionLayout.BootstrapLayer:
                return SharedAppSettingsTemplates.Bootstrap(shared, withAuth);
            default:
                return null;
        }
    }

    private static (string, string?)[] SharedLibraryPackages(bool withLibraryPackages, ScaffoldExtras extras)
    {
        var packages = new List<(string, string?)> { (SharedAppSettingsTemplates.PackageId, null) };
        if (withLibraryPackages)
        {
            packages.AddRange(LibraryPackages(extras).Select(package => (package.Id, (string?)null)));
        }

        return packages.ToArray();
    }

    private static void InsertIntoDirectoryBuildProps(string root, string block)
    {
        var props = Path.Combine(root, "Directory.Build.props");
        var content = File.ReadAllText(props);
        var close = content.LastIndexOf("</Project>", StringComparison.Ordinal);
        File.WriteAllText(props, content[..close] + block + content[close..]);
    }

    // The packages every application's modules need, referenced by the Bootstrap library that composes them.
    private static IEnumerable<PresetPackage> LibraryPackages(ScaffoldExtras extras) =>
        extras.Packages.TryGetValue("all", out var all) ? all : [];
}
