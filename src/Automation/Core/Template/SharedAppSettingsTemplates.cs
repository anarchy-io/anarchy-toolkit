using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// The files of a solution's shared settings: <c>AppSettings</c> in the Infrastructure library, and
/// <c>ModuleAppSettings</c> with the <c>appsettings*.json</c> files in the Bootstrap library, which the root
/// <c>Directory.Build.props</c> links into every other project's output.
/// </summary>
public static class SharedAppSettingsTemplates
{
    /// <summary>
    /// The path of the shared <c>AppSettings</c> class, relative to the Infrastructure library's directory.
    /// </summary>
    public const string AppSettingsPath = "Entity/Configuration/AppSettings.cs";

    /// <summary>
    /// The additive shared settings file that enables the auth service capability after a web application is scaffolded.
    /// </summary>
    public const string AuthServiceAppSettingsPath = "Entity/Configuration/AppSettings.AuthService.cs";

    /// <summary>
    /// The package the shared settings libraries reference.
    /// </summary>
    public const string PackageId = "Anarchy.Toolkit.Bootstrap";

    /// <summary>
    /// The Infrastructure library's files, keyed by path relative to its directory.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Infrastructure(SharedAppSettings shared) => Infrastructure(shared, false);

    /// <summary>
    /// The Infrastructure library's files; with <paramref name="withAuth"/> (a bootstrap plan containing an API or UI
    /// that configures authorization), the shared <c>AppSettings</c> also implements
    /// <c>IAuthServiceAppSettings</c>.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <param name="withAuth">Whether the settings carry the auth service.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Infrastructure(SharedAppSettings shared, bool withAuth) => new Dictionary<string, string>
    {
        [AppSettingsPath] = TemplateFiles.Render(withAuth ? "Shared/AppSettings.Auth.cs" : "Shared/AppSettings.cs", Values(shared, infrastructure: true))
    };

    /// <summary>
    /// A partial settings declaration that adds the auth service capability without replacing the existing shared settings.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <returns>The file content.</returns>
    public static string AuthServiceAppSettings(SharedAppSettings shared) =>
        TemplateFiles.Render("Shared/AppSettings.Auth.Partial.cs", Values(shared, infrastructure: true));

    private static Dictionary<string, string> Values(SharedAppSettings shared, bool infrastructure = false, bool bootstrap = false)
    {
        var values = new Dictionary<string, string>();
        if (infrastructure)
        {
            values["InfrastructureNamespace"] = shared.InfrastructureNamespace;
        }

        if (bootstrap)
        {
            values["BootstrapNamespace"] = shared.BootstrapNamespace;
        }

        return values;
    }

    /// <summary>
    /// The Bootstrap library's files, keyed by path relative to its directory.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Bootstrap(SharedAppSettings shared) => Bootstrap(shared, false);

    /// <summary>
    /// The Bootstrap library's files; with <paramref name="withAuth"/>, <c>ModuleAppSettings</c> also registers the
    /// settings as <c>IAuthServiceAppSettings</c> and <c>appsettings.json</c> has an <c>AuthService</c> section. A later
    /// API or UI scaffold adds the capability through a partial settings file when the shared files support it; conflicts
    /// are reported without replacing existing files.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <param name="withAuth">Whether the settings carry the auth service.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Bootstrap(SharedAppSettings shared, bool withAuth) => !withAuth ? BootstrapFiles(shared) : new Dictionary<string, string>(BootstrapFiles(shared))
    {
        ["DependencyInjection/ModuleAppSettings.cs"] = TemplateFiles.Render("Shared/ModuleAppSettings.Auth.cs", Values(shared, infrastructure: true, bootstrap: true)),
        ["appsettings.json"] = TemplateFiles.Render("Shared/appsettings.Auth.json")
    };

    /// <summary>
    /// The module of the Bootstrap library that applies the presets' modules once, for every application of a
    /// solution with shared settings; each startup applies it before the toolkit's modules.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <param name="modules">The presets' module expressions and usings.</param>
    /// <returns>The file content.</returns>
    public static string LibraryComposition(SharedAppSettings shared, Entity.Preset.PresetCode modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        return TemplateFiles.Render("Shared/ModuleLibraryComposition.cs", new Dictionary<string, string>
        {
            ["BootstrapNamespace"] = shared.BootstrapNamespace,
            ["Usings"] = string.Concat(modules.Usings.Select(ns => $"using {ns};\n")),
            ["Modules"] = string.Concat(modules.Lines.Select(line => $"\n            .UseModule({line}, configuration, environment)"))
        });
    }

    private static IReadOnlyDictionary<string, string> BootstrapFiles(SharedAppSettings shared) => new Dictionary<string, string>
    {
        ["DependencyInjection/ModuleAppSettings.cs"] = TemplateFiles.Render("Shared/ModuleAppSettings.cs", Values(shared, infrastructure: true, bootstrap: true)),
        ["appsettings.json"] = TemplateFiles.Render("Shared/appsettings.json"),
        ["appsettings.Development.json"] = TemplateFiles.Render("Shared/appsettings.Development.json")
    };

    /// <summary>The comment <see cref="DirectoryBuildProps"/> starts with, which marks a solution sharing its settings.</summary>
    public const string DirectoryBuildPropsMarker = "<!-- The shared settings of ";

    /// <summary>
    /// The root <c>Directory.Build.props</c> item group that links the Bootstrap library's <c>appsettings*.json</c>
    /// into the output of every project outside the libraries and the build project.
    /// </summary>
    /// <param name="layout">The solution's layout.</param>
    /// <returns>The <c>ItemGroup</c> element, indented for the root <c>Project</c>.</returns>
    public static string DirectoryBuildProps(SolutionLayout layout)
    {
        var bootstrap = layout.LibraryProjectPath(SolutionLayout.BootstrapLayer);
        var directory = bootstrap[..bootstrap.LastIndexOf('/')].Replace('/', '\\');
        var libraries = layout.Mode == LayeringMode.Folder
            ? Pattern(layout.LibraryRoot ?? $"{layout.Root}/{SolutionLayout.LibraryFolder}") + @"([\\/]|$)"
            : Pattern(layout.Root) + @"[\\/]" + SolutionLayout.LibraryFolder + @"\.";
        return TemplateFiles.Render("Shared/Directory.Build.props.xml", new Dictionary<string, string>
        {
            ["Directory"] = directory,
            ["Libraries"] = libraries
        });
    }

    private static string Pattern(string path) =>
        string.Join(@"[\\/]", path.Replace('\\', '/').Trim('/').Split('/').Select(System.Text.RegularExpressions.Regex.Escape));
}
