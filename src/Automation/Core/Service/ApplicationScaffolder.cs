using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Files;
using Anarchy.Toolkit.Automation.Helpers.Packages;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using Anarchy.Toolkit.Core.Helpers.Ports;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Writes application projects into a solution's layout.
/// </summary>
/// <remarks>
/// Used by <see cref="SolutionBootstrapper"/> for new solutions and directly (through <see cref="Add"/>) for existing
/// ones. Project files come from <see cref="Anarchy.Toolkit.Automation.Core.Template.ApplicationTemplates"/>.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var workspace = SolutionWorkspace.Find(Directory.GetCurrentDirectory())!;
/// ApplicationScaffolder.Add(workspace, new ApplicationSpec(ApplicationKind.Api, "Orders"), versions, Console.WriteLine);
/// </code>
/// </example>
public static partial class ApplicationScaffolder
{
    /// <summary>
    /// Why <paramref name="app"/> cannot join a solution with the <paramref name="taken"/> project names, or null if it can.
    /// </summary>
    /// <param name="layout">The solution's layout.</param>
    /// <param name="app">The application to add.</param>
    /// <param name="taken">The project names already in the solution (compared case-insensitively).</param>
    /// <returns>An error message, or <see langword="null"/> when the application is valid.</returns>
    public static string? Validate(SolutionLayout layout, ApplicationSpec app, IEnumerable<string> taken)
    {
        if (!NameRules.IsValidApplicationName(app.Name))
        {
            return $"'{app.Name}': {NameRules.ApplicationNameHelp}";
        }

        if (NameRules.ReservedApplicationNameHelp(app.Name) is { } reserved)
        {
            return reserved;
        }

        if (UnsupportedCliOption(app) is { } cliOption)
        {
            return new UnsupportedCliApplicationOptionException(cliOption).Message;
        }

        if (app.Container && app.Kind == ApplicationKind.Job && app.JobMode != JobExecutionMode.Worker)
        {
            return "A container job runs as a long-running worker; drop --job-mode once.";
        }

        if (app.ApiLambda && app.Kind != ApplicationKind.Api)
        {
            return "API Gateway Lambda is only available for APIs.";
        }

        if (app.ResponseStreaming && !app.ApiLambda)
        {
            return "Response streaming requires an API Gateway Lambda entry point.";
        }

        if (app.EventLambda && app.Kind != ApplicationKind.Job)
        {
            return "Event Lambda is only available for jobs.";
        }

        if (!Enum.IsDefined(app.JobMode))
        {
            return "Invalid job execution mode.";
        }

        if (!layout.Layers.Contains(layout.ApplicationLayer))
        {
            return $"A {app.Kind} belongs to the {layout.ApplicationLayer} layer, which the solution does not have.";
        }

        if (!layout.Supports(app.Kind))
        {
            return layout.MissingApplicationFolder(app.Kind);
        }

        if (layout.SingleApplicationName(app.Kind) is { } single && !string.Equals(app.Name, single, StringComparison.Ordinal))
        {
            return $"A single-app solution's application is named after its configured runtime/project name: name it '{single}'.";
        }

        var project = layout.ProjectName(app);
        return taken.Contains(project, StringComparer.OrdinalIgnoreCase) ? $"A project named {project} already exists." : null;
    }

    /// <summary>
    /// Writes the project; adding it to the solution is up to the caller. Follows the solution's package management:
    /// under a <c>Directory.Packages.props</c> enabling central management, the package version is pinned there (unless
    /// it already is) and the reference is unversioned; otherwise the reference carries the version. The project
    /// references its layer's library only if that library exists.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="layout">The solution's layout.</param>
    /// <param name="app">The application to create.</param>
    /// <param name="versions">The toolkit package versions; only those of <see cref="ApplicationSpec.PackageIds"/> are used.</param>
    /// <param name="ports">The local HTTP and HTTPS ports of a web host, or <see langword="null"/> for the defaults.</param>
    /// <param name="solutionName">The solution name, prefixing the project's root namespace.</param>
    /// <param name="sharedSettings">
    /// The libraries holding the solution's shared settings, or <see langword="null"/> for the application's own.
    /// </param>
    /// <exception cref="System.InvalidOperationException">Thrown when the project directory already exists.</exception>
    /// <exception cref="UnsupportedCliApplicationOptionException">Thrown when a CLI application asks for a container or a Lambda handler.</exception>
    public static void Create(string root, SolutionLayout layout, ApplicationSpec app, ToolkitPackageVersions versions, (int Http, int Https)? ports,
        string solutionName, SharedAppSettings? sharedSettings = null) =>
        Create(root, layout, app, versions, ports, solutionName, sharedSettings, ScaffoldExtras.None);

    /// <summary>
    /// Creates the application's project as the overload without <paramref name="extras"/> does, adding what the solution's preferences and presets contribute (<paramref name="extras"/>): their
    /// packages and modules, the host-builder lines, the Parameter Store source and, for jobs, the heartbeat.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="layout">The solution's layout.</param>
    /// <param name="app">The application.</param>
    /// <param name="versions">The toolkit package versions.</param>
    /// <param name="ports">The local ports of a web host.</param>
    /// <param name="solutionName">The namespace root.</param>
    /// <param name="sharedSettings">The libraries holding shared settings, or <see langword="null"/>.</param>
    /// <param name="extras">The preferences' and presets' contributions.</param>
    /// <exception cref="UnsupportedCliApplicationOptionException">Thrown when a CLI application asks for a container or a Lambda handler.</exception>
    public static void Create(string root, SolutionLayout layout, ApplicationSpec app, ToolkitPackageVersions versions, (int Http, int Https)? ports,
        string solutionName, SharedAppSettings? sharedSettings, ScaffoldExtras extras)
    {
        ArgumentNullException.ThrowIfNull(extras);
        if (UnsupportedCliOption(app) is { } cliOption)
        {
            throw new UnsupportedCliApplicationOptionException(cliOption);
        }

        app = app with { Heartbeat = app.Kind == ApplicationKind.Job && extras.Heartbeat };
        root = Path.GetFullPath(root);
        var directory = Path.Combine(root, layout.ProjectDirectory(app));
        if (Directory.Exists(directory) || File.Exists(directory))
        {
            throw new InvalidOperationException($"{directory} already exists.");
        }

        var library = layout.LibraryOf(app.Kind) is { } path && File.Exists(Path.Combine(root, path))
            ? Path.GetRelativePath(directory, Path.Combine(root, path)).Replace('\\', '/')
            : null;
        var central = CentralPackages.Find(directory);
        var presetPackages = extras.PackagesFor(app.Kind);
        var extraPackages = app.PackageIds.Skip(1).Where(id => id != ApplicationSpec.SwaggerPackageId)
            .Select(id => (id, central is null ? versions[id] : (string?)null))
            .Concat(presetPackages.Select(package => (package.Id, central is null ? package.Version : (string?)null)))
            .ToArray();
        var libraries = layout.IsSingleApplication && sharedSettings is null
            ? new SingleAppLibraries(layout.LibraryNamespace(SolutionLayout.InfrastructureLayer, solutionName),
                layout.LibraryNamespace(SolutionLayout.BootstrapLayer, solutionName))
            : null;
        var context = new ApplicationContext(app, layout.ProjectName(app), layout.RootNamespace(app, solutionName),
            central is null ? versions[app.PackageId] : null, ports, library)
        {
            SwaggerPackageVersion = central is null && app.HasSwagger ? versions[ApplicationSpec.SwaggerPackageId] : null,
            LayeringMode = layout.Mode,
            SharedSettings = sharedSettings,
            Libraries = libraries,
            InheritsBuildProperties = ApplicationTemplates.InheritsBuildProperties(root),
            Extras = extras,
            ExtraPackages = extraPackages
        };
        var libraryFiles = ApplicationTemplates.RenderLibraries(context);
        var missingLayer = libraryFiles.Keys.FirstOrDefault(layer =>
            !layout.Layers.Contains(layer) || !File.Exists(Path.Combine(root, layout.LibraryProjectPath(layer))));
        if (missingLayer is not null)
        {
            throw new InvalidOperationException(
                $"A single-app solution's application keeps its settings in the {missingLayer} library, but {layout.LibraryProjectPath(missingLayer)} does not exist.");
        }

        var applicationFiles = ApplicationTemplates.Render(context);
        var newAuth = sharedSettings is not null && app.Kind is (ApplicationKind.Api or ApplicationKind.Ui)
            ? PlanSharedAuthService(root, layout, sharedSettings)
            : null;
        if (central is not null)
        {
            foreach (var packageId in app.PackageIds)
            {
                CentralPackages.Ensure(central, packageId, versions[packageId]);
            }

            foreach (var package in presetPackages)
            {
                CentralPackages.Ensure(central, package.Id, package.Version);
            }
        }

        if (newAuth is { } auth)
        {
            FileHelper.WriteNewText(auth.Path, auth.Content);
        }

        foreach (var (file, content) in applicationFiles)
        {
            FileHelper.WriteNewText(Path.Combine(directory, file), content);
        }

        if (libraries is not null)
        {
            FileHelper.WriteNewText(Path.Combine(directory, "README.md"), ApplicationTemplates.ApplicationReadme(context, layout));
        }

        var libraryPackages = ApplicationTemplates.LibraryPackages(context);
        foreach (var (layer, files) in libraryFiles)
        {
            var project = Path.Combine(root, layout.LibraryProjectPath(layer));
            foreach (var (file, content) in files)
            {
                FileHelper.WriteNewText(Path.Combine(Path.GetDirectoryName(project)!, file), content);
            }

            foreach (var packageId in libraryPackages.TryGetValue(layer, out var ids) ? ids : [])
            {
                if (central is not null)
                {
                    CentralPackages.Ensure(central, packageId, versions[packageId]);
                }

                ProjectPackageReferences.Ensure(project, packageId, central is null ? versions[packageId] : null);
            }
        }
        MakeTargetFiles.Ensure(root, MakeTargetsFor(app),
            layout.IsSingleApplication ? (layout.ProjectName(app), layout.ProjectPath(app)) : null, null);
        SolutionGuideFiles.RefreshReadmeMap(root);
    }

    // A command-line application has no web host, so no container, Lambda handler or Swagger.
    private static string? UnsupportedCliOption(ApplicationSpec app)
    {
        if (app.Kind != ApplicationKind.Cli)
        {
            return null;
        }

        if (app.Container)
        {
            return "container";
        }

        if (app.ApiLambda)
        {
            return "API Gateway Lambda";
        }

        return app.EventLambda ? "event Lambda" : null;
    }

    private static (string Path, string Content)? PlanSharedAuthService(string root, SolutionLayout layout, SharedAppSettings shared)
    {
        var infrastructureDirectory = Path.GetDirectoryName(Path.Combine(root, layout.LibraryProjectPath(SolutionLayout.InfrastructureLayer)))!;
        var appSettingsPath = Path.Combine(infrastructureDirectory, SharedAppSettingsTemplates.AppSettingsPath);
        var authSettingsPath = Path.Combine(infrastructureDirectory, SharedAppSettingsTemplates.AuthServiceAppSettingsPath);
        var bootstrapDirectory = Path.GetDirectoryName(Path.Combine(root, layout.LibraryProjectPath(SolutionLayout.BootstrapLayer)))!;
        var moduleAppSettingsPath = Path.Combine(bootstrapDirectory, "DependencyInjection", "ModuleAppSettings.cs");

        if (!File.Exists(appSettingsPath))
        {
            throw new SharedSettingsFileMissingException(Path.GetRelativePath(root, appSettingsPath));
        }

        if (!File.Exists(moduleAppSettingsPath))
        {
            throw new SharedSettingsFileMissingException(Path.GetRelativePath(root, moduleAppSettingsPath));
        }

        var appSettings = File.ReadAllText(appSettingsPath);
        var authSettings = File.Exists(authSettingsPath) ? File.ReadAllText(authSettingsPath) : null;
        var hasAuthInAppSettings = DeclaresAuthServiceInterface(appSettings);
        var hasAuthInPartial = authSettings is not null && DeclaresAuthServiceInterface(authSettings);
        if (authSettings is not null && !hasAuthInPartial && !hasAuthInAppSettings)
        {
            throw new SharedAuthSettingsFileConflictException(Path.GetRelativePath(root, authSettingsPath));
        }

        if (!hasAuthInAppSettings && !DeclaresPartialAppSettings(appSettings))
        {
            throw new SharedAppSettingsNotPartialException(Path.GetRelativePath(root, appSettingsPath));
        }

        var moduleAppSettings = File.ReadAllText(moduleAppSettingsPath);
        var hasRegistration = moduleAppSettings.Contains("TryAddSingleton<IAuthServiceAppSettings>", StringComparison.Ordinal) ||
                             moduleAppSettings.Contains("AddSingleton<IAuthServiceAppSettings>", StringComparison.Ordinal);
        var supportsConditionalRegistration = hasRegistration &&
            moduleAppSettings.Contains("typeof(IAuthServiceAppSettings).IsAssignableFrom(typeof(AppSettings))", StringComparison.Ordinal);
        if (hasAuthInAppSettings || hasAuthInPartial)
        {
            if (!hasRegistration)
            {
                throw new SharedAppSettingsModuleRegistrationMissingException(Path.GetRelativePath(root, moduleAppSettingsPath));
            }
        }
        else if (!supportsConditionalRegistration)
        {
            throw new SharedAppSettingsModuleRegistrationNotConditionalException(Path.GetRelativePath(root, moduleAppSettingsPath));
        }

        return !hasAuthInAppSettings && !hasAuthInPartial
            ? (authSettingsPath, SharedAppSettingsTemplates.AuthServiceAppSettings(shared))
            : null;
    }

    private static bool DeclaresAuthServiceInterface(string content) =>
        AuthServiceInterfacePattern().IsMatch(content);

    private static bool DeclaresPartialAppSettings(string content)
    {
        var declarations = AppSettingsDeclarationPattern().Matches(content);
        return declarations.Count == 1 && declarations[0].Groups["partial"].Success;
    }

    [GeneratedRegex(@"\bclass\s+AppSettings\b[^;{]*:\s*[^;{]*\bIAuthServiceAppSettings\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AuthServiceInterfacePattern();

    [GeneratedRegex(@"(?<partial>\bpartial\s+)?\bclass\s+AppSettings\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AppSettingsDeclarationPattern();

    // The make targets an application needs: running it, running several in a monorepo, and publishing its container.
    private static IEnumerable<string> MakeTargetsFor(ApplicationSpec app)
    {
        yield return MakeTargetFiles.Application;
        if (app.Container)
        {
            yield return MakeTargetFiles.Container;
        }
    }

    /// <summary>
    /// The path, relative to the Bootstrap library, of the module that applies the presets' modules once for every
    /// application of a solution with shared settings.
    /// </summary>
    public const string LibraryCompositionPath = "DependencyInjection/ModuleLibraryComposition.cs";

    /// <summary>
    /// The preference choosing between shared and isolated application settings.
    /// </summary>
    public const string SharedSettingsPreference = "scaffolding.appSettings";

    /// <summary>
    /// The <see cref="SharedSettingsPreference"/> value of shared settings.
    /// </summary>
    public const string SharedSettingsValue = "shared";

    /// <summary>
    /// Whether the solution at <paramref name="root"/> shares one <c>AppSettings</c>: the
    /// <see cref="SharedSettingsPreference"/> when saved (<c>shared</c> or <c>isolated</c>), else whether its
    /// <c>Directory.Build.props</c> copies the shared settings, as bootstrapping a shared solution writes it.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <returns><see langword="true"/> when applications share the settings.</returns>
    public static bool UsesSharedSettings(string root)
    {
        if (AutomationPreferences.Read(root).Get<string>(SharedSettingsPreference) is { } saved)
        {
            return saved == SharedSettingsValue;
        }

        var props = Path.Combine(root, "Directory.Build.props");
        return File.Exists(props) && File.ReadAllText(props).Contains(SharedAppSettingsTemplates.DirectoryBuildPropsMarker, StringComparison.Ordinal);
    }

    /// <summary>
    /// The shared settings of a solution, whose Infrastructure library must hold the shared <c>AppSettings</c>.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="layout">The solution's layout.</param>
    /// <param name="solutionName">The solution name.</param>
    /// <returns>The libraries' root namespaces.</returns>
    /// <exception cref="System.InvalidOperationException">Thrown when the layout or the solution has no shared settings.</exception>
    public static SharedAppSettings SharedSettingsOf(string root, SolutionLayout layout, string solutionName)
    {
        if (!layout.SupportsSharedAppSettings)
        {
            throw new InvalidOperationException($"{SharedSettingsPreference} is shared, but the layout has no separate {SolutionLayout.InfrastructureLayer} and {SolutionLayout.BootstrapLayer} libraries.");
        }

        var infrastructure = layout.LibraryProjectPath(SolutionLayout.InfrastructureLayer);
        var settings = Path.Combine(root, infrastructure[..infrastructure.LastIndexOf('/')], SharedAppSettingsTemplates.AppSettingsPath);
        if (!File.Exists(settings))
        {
            throw new InvalidOperationException($"{SharedSettingsPreference} is shared, but {Path.GetRelativePath(root, settings)} does not exist; create it or set {SharedSettingsPreference} to isolated.");
        }

        return new SharedAppSettings(layout.LibraryNamespace(SolutionLayout.InfrastructureLayer, solutionName),
            layout.LibraryNamespace(SolutionLayout.BootstrapLayer, solutionName));
    }

    /// <summary>
    /// Adds an application to an existing solution, on the next free local ports.
    /// </summary>
    /// <param name="workspace">The opened solution.</param>
    /// <param name="app">The application to add.</param>
    /// <param name="versions">The toolkit package versions.</param>
    /// <param name="progress">Receives progress messages; <see langword="null"/> discards them.</param>
    /// <exception cref="System.InvalidOperationException">Thrown when the application is invalid for the solution (see <see cref="Validate"/>), or when its directory already exists.</exception>
    public static void Add(SolutionWorkspace workspace, ApplicationSpec app, ToolkitPackageVersions versions, Action<string>? progress = null)
    {
        if (Validate(workspace.Layout, app, workspace.ProjectNames) is { } error)
        {
            throw new InvalidOperationException(error);
        }

        var report = progress ?? (_ => { });
        var ports = LocalPorts.Assign(app.IsWebHost ? [app] : Array.Empty<ApplicationSpec>(), workspace.UsedPorts);

        var solutionNamespace = workspace.Namespace;
        var shared = UsesSharedSettings(workspace.Root)
            ? SharedSettingsOf(workspace.Root, workspace.Layout, solutionNamespace)
            : null;
        var extras = Preset.PresetCatalog.ExtrasOf(workspace.Root);
        var composition = Path.Combine(workspace.Root, workspace.Layout.LibraryProjectPath(SolutionLayout.BootstrapLayer));
        if (shared is not null && File.Exists(Path.Combine(Path.GetDirectoryName(composition)!, LibraryCompositionPath)))
        {
            extras = extras with { ModulesInLibrary = true, LibraryCompositionNamespace = $"{shared.BootstrapNamespace}.DependencyInjection" };
        }

        var testDirectory = app.IsWebHost ? DependencyInjectionTestProject.Find(workspace.Root) : null;
        var testProject = testDirectory is null ? null : Path.Combine(workspace.Root, testDirectory, Path.GetFileName(testDirectory) + ".csproj");
        if (testDirectory is not null)
        {
            DependencyInjectionTestProject.Preflight(workspace.Root, testDirectory, testProject!, workspace.Layout, app, solutionNamespace, versions);
        }

        var commonProject = workspace.Layout.IsSingleApplication ? CommonTestProjectReference.Find(workspace.Root) : null;
        var applicationProject = Path.Combine(workspace.Root, workspace.Layout.ProjectPath(app));
        if (commonProject is not null)
        {
            CommonTestProjectReference.Preflight(commonProject, applicationProject);
        }

        report($"Creating {workspace.Layout.ProjectPath(app)}");
        Create(workspace.Root, workspace.Layout, app, versions, ports.TryGetValue(app, out var port) ? port : null, solutionNamespace, shared, extras);
        if (testDirectory is not null)
        {
            report($"Adding a DI test to {testDirectory}");
            DependencyInjectionTestProject.Ensure(workspace.Root, testDirectory, testProject!, workspace.Layout, app, solutionNamespace, versions);
        }

        report($"Adding it to {Path.GetFileName(workspace.SolutionFile)}");
        SolutionFiles.Add(workspace.Root, workspace.SolutionFile, [workspace.Layout.ProjectPath(app)]);
        if (commonProject is not null && CommonTestProjectReference.Ensure(commonProject, applicationProject))
        {
            report($"Adding a reference to {workspace.Layout.ProjectPath(app)} in {Path.GetRelativePath(workspace.Root, commonProject)}");
        }
    }
}
