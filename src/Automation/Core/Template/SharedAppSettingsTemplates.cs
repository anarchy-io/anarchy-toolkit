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
    /// The Infrastructure library's files; with <paramref name="withAuth"/> (a solution with an API, whose template
    /// configures authorization), the shared <c>AppSettings</c> also implements <c>IAuthServiceAppSettings</c>.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <param name="withAuth">Whether the settings carry the auth service.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Infrastructure(SharedAppSettings shared, bool withAuth) => !withAuth ? InfrastructureFiles(shared) : new Dictionary<string, string> {
        [AppSettingsPath] = $$"""
            using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
            using System.ComponentModel.DataAnnotations;

            namespace {{shared.InfrastructureNamespace}}.Entity.Configuration;

            /// <summary>
            /// The settings every application of the solution binds from the shared <c>appsettings*.json</c> files of the
            /// Bootstrap library, including the auth service the APIs validate tokens against.
            /// </summary>
            public sealed class AppSettings : IAuthServiceAppSettings
            {
                /// <summary>The auth service APIs validate tokens against.</summary>
                [Required] public AuthServiceSettings AuthService { get; init; } = default!;

                /// <summary>
                /// The OAuth service UI users sign in against with their client credentials.
                /// </summary>
                [Required] public Uri AuthServiceBaseUrl { get; init; } = new("https://auth.example.local/");

                /// <summary>
                /// The scope a UI requests at login; empty grants every scope allowed for the client.
                /// </summary>
                public string? Scope { get; init; }
            }

            """
    };

    private static IReadOnlyDictionary<string, string> InfrastructureFiles(SharedAppSettings shared) => new Dictionary<string, string> {
        [AppSettingsPath] = $$"""
            using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
            using System.ComponentModel.DataAnnotations;

            namespace {{shared.InfrastructureNamespace}}.Entity.Configuration;

            /// <summary>
            /// The settings every application of the solution binds from the shared <c>appsettings*.json</c> files of the
            /// Bootstrap library. Implement further capability interfaces (e.g. <c>IAuthServiceAppSettings</c>) as needed.
            /// </summary>
            public sealed class AppSettings : IAppSettings
            {
                /// <summary>
                /// The OAuth service UI users sign in against with their client credentials.
                /// </summary>
                [Required] public Uri AuthServiceBaseUrl { get; init; } = new("https://auth.example.local/");

                /// <summary>
                /// The scope a UI requests at login; empty grants every scope allowed for the client.
                /// </summary>
                public string? Scope { get; init; }
            }

            """
    };

    /// <summary>
    /// The Bootstrap library's files, keyed by path relative to its directory.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Bootstrap(SharedAppSettings shared) => Bootstrap(shared, false);

    /// <summary>
    /// The Bootstrap library's files; with <paramref name="withAuth"/>, <c>ModuleAppSettings</c> also registers the
    /// settings as <c>IAuthServiceAppSettings</c> and <c>appsettings.json</c> has an <c>AuthService</c> section.
    /// </summary>
    /// <param name="shared">The libraries' root namespaces.</param>
    /// <param name="withAuth">Whether the settings carry the auth service.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Bootstrap(SharedAppSettings shared, bool withAuth) => !withAuth ? BootstrapFiles(shared) : new Dictionary<string, string>(BootstrapFiles(shared)) {
        ["DependencyInjection/ModuleAppSettings.cs"] = $$"""
            using {{shared.InfrastructureNamespace}}.Entity.Configuration;
            using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
            using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
            using Microsoft.Extensions.DependencyInjection;

            namespace {{shared.BootstrapNamespace}}.DependencyInjection;

            /// <summary>
            /// Binds the shared <see cref="AppSettings"/> and registers it as itself, as <c>IAppSettings</c> and as
            /// <c>IAuthServiceAppSettings</c>, which the toolkit's components resolve at runtime.
            /// </summary>
            public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>
            {
                /// <inheritdoc />
                protected override IServiceCollection RegisterAdditionalTypesForSettings(IServiceCollection services) =>
                    services.AddSingleton<IAuthServiceAppSettings>(sp => sp.GetRequiredService<AppSettings>());
            }

            """,
        ["appsettings.json"] = """
            {
              "AuthService": {
                "Host": "https://auth.example.local/",
                "ClientId": "api",
                "ClientSecretName": "api-client-secret"
              },
              "AuthServiceBaseUrl": "https://auth.example.local/"
            }

            """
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
        var usings = string.Concat(modules.Usings.Select(ns => $"using {ns};\n"));
        var lines = string.Concat(modules.Lines.Select(line => $"\n            .UseModule({line}, configuration, environment)"));
        return $$"""
            using Anarchy.Toolkit.Core.Composition.Module;
            using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.Hosting;
            {{usings}}
            namespace {{shared.BootstrapNamespace}}.DependencyInjection;

            /// <summary>The solution's own modules, applied by every application before the toolkit's modules.</summary>
            public sealed class ModuleLibraryComposition : IDependencyInjectionModule
            {
                /// <inheritdoc />
                public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
                                                           IHostEnvironment environment) =>
                    services{{lines}};
            }

            """;
    }

    private static IReadOnlyDictionary<string, string> BootstrapFiles(SharedAppSettings shared) => new Dictionary<string, string> {
        ["DependencyInjection/ModuleAppSettings.cs"] = $$"""
            using {{shared.InfrastructureNamespace}}.Entity.Configuration;
            using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;

            namespace {{shared.BootstrapNamespace}}.DependencyInjection;

            /// <summary>
            /// Binds the shared <see cref="AppSettings"/> and registers it as itself and as <c>IAppSettings</c>, which the
            /// toolkit's components resolve at runtime. Override <c>RegisterAdditionalTypesForSettings</c> to expose
            /// further capability interfaces.
            /// </summary>
            public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>;

            """,
        ["appsettings.json"] = """
            {
              "AuthServiceBaseUrl": "https://auth.example.local/"
            }

            """,
        ["appsettings.Development.json"] = """
            {
            }

            """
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
        return $$"""
              <!-- The shared settings of {{directory}}, copied next to every application and test assembly. -->
              <ItemGroup Condition="!$([System.Text.RegularExpressions.Regex]::IsMatch($([MSBuild]::MakeRelative('$(MSBuildThisFileDirectory)', '$(MSBuildProjectDirectory)')), '^({{libraries}}|build([\\/]|$))'))">
                <Content Include="$(MSBuildThisFileDirectory){{directory}}\appsettings*.json"
                         Link="%(Filename)%(Extension)"
                         CopyToOutputDirectory="PreserveNewest" />
              </ItemGroup>

            """;
    }

    private static string Pattern(string path) =>
        string.Join(@"[\\/]", path.Replace('\\', '/').Trim('/').Split('/').Select(System.Text.RegularExpressions.Regex.Escape));
}
