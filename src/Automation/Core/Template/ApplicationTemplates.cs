using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Core.Helpers.Ports;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// The starter files of each <see cref="ApplicationKind"/>, keyed by path relative to the project directory, and the
/// project files and READMEs of libraries, rendered from the embedded templates (see <see cref="TemplateFiles"/>).
/// </summary>
public static class ApplicationTemplates
{
    /// <summary>The documentation site of the toolkit, which generated READMEs link to.</summary>
    public const string DocumentationUrl = "https://anarchy-io.github.io/anarchy-toolkit/";

    /// <summary>
    /// The starter files of the context's application, keyed by path relative to the project directory.
    /// </summary>
    /// <remarks>
    /// In a single-app layout (<see cref="ApplicationContext.Libraries"/>), the settings and the fake auth service go
    /// to the layer libraries instead; see <see cref="RenderLibraries"/>.
    /// </remarks>
    /// <param name="context">The application to render.</param>
    /// <returns>The file contents, keyed by path relative to the project directory.</returns>
    /// <exception cref="System.ArgumentOutOfRangeException">Thrown when the application kind is unknown.</exception>
    public static IReadOnlyDictionary<string, string> Render(ApplicationContext context)
    {
        var files = RenderAll(context).App;
        var startup = $"Composition/{context.StartupName}.cs";
        if (files.TryGetValue(startup, out var startupText))
        {
            files[startup] = PresetRendering.Startup(startupText, context);
        }

        return context.SharedSettings is null
            ? files
            : files.Where(file => file.Key is not ("Composition/DependencyInjection/ModuleAppSettings.cs" or
                    "Infrastructure/Entity/Configuration/AppSettings.cs" or "appsettings.json"))
                .ToDictionary(file => file.Key, file => file.Value);
    }

    /// <summary>
    /// The files a single-app application puts in the layer libraries below it, keyed by layer, then by path relative
    /// to the library's directory; empty unless <see cref="ApplicationContext.Libraries"/> is set.
    /// </summary>
    /// <param name="context">The application to render.</param>
    /// <returns>The files of each library.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RenderLibraries(ApplicationContext context) =>
        RenderAll(context).Libraries.ToDictionary(entry => entry.Key, entry => (IReadOnlyDictionary<string, string>)entry.Value);

    /// <summary>
    /// The packages a single-app application's library files need, keyed by layer: the toolkit's
    /// <c>Anarchy.Toolkit.Bootstrap</c> in Infrastructure and Bootstrap, which also references the application's own
    /// package. Empty unless <see cref="ApplicationContext.Libraries"/> is set.
    /// </summary>
    /// <param name="context">The application.</param>
    /// <returns>The package IDs of each library.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> LibraryPackages(ApplicationContext context) => context.Libraries is null
        ? new Dictionary<string, IReadOnlyList<string>>()
        : new Dictionary<string, IReadOnlyList<string>>
        {
            [SolutionLayout.InfrastructureLayer] = [SharedAppSettingsTemplates.PackageId],
            [SolutionLayout.BootstrapLayer] = [SharedAppSettingsTemplates.PackageId, context.App.PackageId]
        };

    private static ScaffoldFiles RenderAll(ApplicationContext context) => context.App.Kind switch
    {
        ApplicationKind.Api => ApiTemplate.Render(context),
        ApplicationKind.Ui => UiTemplate.Render(context),
        ApplicationKind.Job => JobTemplate.Render(context),
        ApplicationKind.Cli => CliTemplate.Render(context),
        _ => throw new ArgumentOutOfRangeException(nameof(context), context.App.Kind, null)
    };

    /// <summary>
    /// A library project of a layer, referencing the layer below it unless <paramref name="lowerLayerReference"/>
    /// (relative to the library's directory) is null, and declaring its own build properties.
    /// </summary>
    /// <param name="lowerLayerReference">The lower layer's project path, or <see langword="null"/> for the innermost layer.</param>
    /// <param name="rootNamespace">The root namespace and assembly name, or <see langword="null"/> for the project name.</param>
    /// <param name="packages">The package references, each versioned unless its version is null (central package management).</param>
    /// <param name="packageVersion">
    /// In a package monorepo, the version the library is published with, under a package ID equal to its root namespace;
    /// <see langword="null"/> for a plain library.
    /// </param>
    /// <returns>The <c>.csproj</c> content.</returns>
    public static string Library(string? lowerLayerReference, string? rootNamespace = null,
        IEnumerable<(string Id, string? Version)>? packages = null, string? packageVersion = null) =>
        Library(lowerLayerReference, rootNamespace, packages, packageVersion, inheritBuildProperties: false);

    /// <summary>
    /// A library project of a layer, as the overload without <paramref name="inheritBuildProperties"/> renders it.
    /// </summary>
    /// <param name="lowerLayerReference">The lower layer's project path, or <see langword="null"/> for the innermost layer.</param>
    /// <param name="rootNamespace">The root namespace and assembly name, or <see langword="null"/> for the project name.</param>
    /// <param name="packages">The package references, each versioned unless its version is null.</param>
    /// <param name="packageVersion">In a package monorepo, the version the library is published with.</param>
    /// <param name="inheritBuildProperties">
    /// Whether the solution's <c>Directory.Build.props</c> already sets the target framework, nullable and implicit
    /// usings (see <see cref="InheritsBuildProperties"/>), so the project leaves them out.
    /// </param>
    /// <returns>The <c>.csproj</c> content.</returns>
    public static string Library(string? lowerLayerReference, string? rootNamespace, IEnumerable<(string Id, string? Version)>? packages,
        string? packageVersion, bool inheritBuildProperties) => ProjectFile(new ProjectSpec
        {
            InheritsBuildProperties = inheritBuildProperties,
            RootNamespace = rootNamespace,
            PackageId = packageVersion is null ? null : rootNamespace,
            PackageVersion = packageVersion,
            ProjectReferences = lowerLayerReference is null ? [] : [lowerLayerReference],
            Packages = packages?.ToArray() ?? []
        });

    /// <summary>
    /// Whether the <c>Directory.Build.props</c> at <paramref name="root"/> sets the target framework, so generated
    /// projects can leave their build properties to it, as a bootstrapped solution's does.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <returns><see langword="true"/> when the props file sets <c>TargetFramework</c>.</returns>
    public static bool InheritsBuildProperties(string root)
    {
        var props = Path.Combine(root, "Directory.Build.props");
        return File.Exists(props) && File.ReadAllText(props).Contains("<TargetFramework>", StringComparison.Ordinal);
    }

    /// <summary>The first version of a new package.</summary>
    public const string InitialPackageVersion = "1.0.0";

    /// <summary>
    /// The <c>RELEASE-NOTES.md</c> of a new package, read by <c>make release_notes</c> and packed as its release notes.
    /// </summary>
    /// <returns>The file's content.</returns>
    public static string ReleaseNotes() => TemplateFiles.Render("Project/RELEASE-NOTES.md", new Dictionary<string, string>
    {
        ["Version"] = InitialPackageVersion
    });

    /// <summary>
    /// The <c>README.md</c> of a layer's library: what the layer holds and where it fits between the others.
    /// </summary>
    /// <param name="projectName">The project name, the README's title.</param>
    /// <param name="layer">The library's layer.</param>
    /// <param name="layers">The solution's layers, innermost first.</param>
    /// <returns>The file's content.</returns>
    public static string LibraryReadme(string projectName, string layer, IReadOnlyList<string> layers)
    {
        var purpose = layer is "Core" or SolutionLayout.InfrastructureLayer or SolutionLayout.BootstrapLayer or SolutionLayout.RuntimeLayer
            ? TemplateFiles.Render($"Readme/Layer/{layer}.md")
            : TemplateFiles.Render("Readme/Layer/Other.md", new Dictionary<string, string> { ["Layer"] = layer });
        var index = layers.ToList().IndexOf(layer);
        var lower = index > 0 ? layers.Take(index).ToArray() : [];
        var upper = index >= 0 ? layers.Skip(index + 1).ToArray() : [];
        var position = $"It belongs to the `{layer}` layer of `{string.Join(" < ", layers)}`: " +
                       (lower.Length == 0 ? "the innermost one, so it references no other layer" : $"it may reference {Code(lower)}, never the layers above it") +
                       (upper.Length == 0 ? "." : $", and {Code(upper)} may reference it.") +
                       " `make check_layering` enforces this direction.";
        return TemplateFiles.Render("Readme/Library.md", new Dictionary<string, string>
        {
            ["ProjectName"] = projectName,
            ["Purpose"] = purpose,
            ["Position"] = position
        });
    }

    /// <summary>
    /// The <c>README.md</c> of a single-app solution's application, the only project of its final layer.
    /// </summary>
    /// <param name="context">The application.</param>
    /// <param name="layout">The solution's layout.</param>
    /// <returns>The file's content.</returns>
    public static string ApplicationReadme(ApplicationContext context, SolutionLayout layout)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(layout);
        var kind = context.App.Kind;
        var layers = layout.Layers;
        var layer = layout.ApplicationLayer;
        var index = layers.ToList().IndexOf(layer);
        return TemplateFiles.Render("Readme/Application.md", new Dictionary<string, string>
        {
            ["ProjectName"] = context.ProjectName,
            ["Purpose"] = TemplateFiles.Render($"Readme/Application/{kind}.md"),
            ["Layer"] = layer,
            ["Layers"] = string.Join(" < ", layers),
            ["Lower"] = index > 0 ? layers[index - 1] : "no library",
            ["Composition"] = TemplateFiles.Render(kind == ApplicationKind.Cli ? "Readme/Composition/Cli.md" : "Readme/Composition/Host.md"),
            ["Extra"] = kind switch
            {
                ApplicationKind.Api => ", the controllers under `Presentation/` and its `appsettings.json`",
                ApplicationKind.Ui => " and the Blazor components under `Template/`",
                ApplicationKind.Cli => " and the commands under `Presentation/Command/`",
                _ => " and the services only this job runs"
            },
            ["Links"] = kind switch
            {
                ApplicationKind.Ui => $"- [Building UIs]({DocumentationUrl}guides/building-uis.html).\n",
                ApplicationKind.Api => $"- [Endpoints]({DocumentationUrl}conventions/endpoints.html).\n",
                ApplicationKind.Cli => $"- [Runtime.Cli]({DocumentationUrl}packages/Runtime.Cli/): commands, help and exit codes.\n",
                _ => ""
            }
        });
    }

    private static string Code(IEnumerable<string> layers) => string.Join(", ", layers.Select(layer => $"`{layer}`"));

    /// <summary>
    /// A non-packable application project on <paramref name="sdk"/>, referencing its toolkit packages and layer library.
    /// </summary>
    internal static string Project(string sdk, ApplicationContext context, bool exe) => ProjectFile(new ProjectSpec
    {
        Sdk = sdk,
        InheritsBuildProperties = context.InheritsBuildProperties,
        StartupObject = exe ? $"{context.Namespace}.{Path.GetFileNameWithoutExtension(WebEntryPointTemplates.EntryPointFile(context.App))}" : null,
        RootNamespace = context.Namespace,
        Application = true,
        Properties = context.App.ApiLambda || context.App.EventLambda ? ["<AWSProjectType>Lambda</AWSProjectType>"] : [],
        ProjectReferences = context.LibraryReference is null ? [] : [context.LibraryReference],
        Packages = [
            (context.App.PackageId, context.PackageVersion),
            .. context.App.HasSwagger ? [(ApplicationSpec.SwaggerPackageId, context.SwaggerPackageVersion)] : Array.Empty<(string, string?)>(),
            .. context.ExtraPackages
        ]
    });

    /// <summary>A project file, grouped and commented as the bootstrapped projects are.</summary>
    internal static string ProjectFile(ProjectSpec spec)
    {
        var properties = new List<string>();
        if (spec.StartupObject is not null)
        {
            properties.AddRange(["<OutputType>Exe</OutputType>", $"<StartupObject>{spec.StartupObject}</StartupObject>"]);
        }
        else if (spec.Exe)
        {
            properties.Add("<OutputType>Exe</OutputType>");
        }

        if (spec.RootNamespace is not null)
        {
            properties.AddRange([$"<RootNamespace>{spec.RootNamespace}</RootNamespace>", $"<AssemblyName>{spec.RootNamespace}</AssemblyName>"]);
        }

        if (spec.PackageId is not null)
        {
            properties.Add($"<PackageId>{spec.PackageId}</PackageId>");
        }

        if (spec.PackageVersion is not null)
        {
            properties.Add($"<Version>{spec.PackageVersion}</Version>");
        }

        properties.AddRange(spec.Properties);
        var text = (spec.InheritsBuildProperties ? "" : TemplateFiles.Render("Project/BuildProperties.xml")) +
                   string.Concat(properties.Select(property => $"    {property}\n")) +
                   (spec.Application ? "\n    <!-- An application, not a library: keep it out of NuGet packing. -->\n    <IsPackable>false</IsPackable>\n" : "");
        var groups = new List<string>();
        if (spec.ProjectReferences.Count > 0)
        {
            groups.Add(ItemGroup("Local Dependencies", spec.ProjectReferences.Select(reference => $"<ProjectReference Include=\"{reference.Replace('/', '\\')}\" />")));
        }

        groups.AddRange(spec.ItemGroups.Select(group => ItemGroup(group.Comment, group.Items)));
        if (spec.Packages.Count > 0)
        {
            groups.Add(ItemGroup("External Dependencies", spec.Packages.Select(package => PackageReference(package.Id, package.Version))));
        }

        return TemplateFiles.Render("Project/Project.csproj", new Dictionary<string, string>
        {
            ["Sdk"] = spec.Sdk,
            ["Properties"] = text,
            ["ItemGroups"] = string.Concat(groups) + spec.Targets
        });
    }

    private static string ItemGroup(string comment, IEnumerable<string> items) => TemplateFiles.Render("Project/ItemGroup.xml", new Dictionary<string, string>
    {
        ["Comment"] = comment,
        ["Items"] = string.Concat(items.Select(item => $"    {item}\n"))
    });

    /// <summary>
    /// A <c>PackageReference</c>, versioned unless <paramref name="version"/> is null (central package management).
    /// </summary>
    /// <param name="packageId">The package ID.</param>
    /// <param name="version">The version, or <see langword="null"/> to omit the <c>Version</c> attribute.</param>
    /// <returns>The <c>PackageReference</c> element.</returns>
    public static string PackageReference(string packageId, string? version) => version is null
        ? $"<PackageReference Include=\"{packageId}\" />"
        : $"<PackageReference Include=\"{packageId}\" Version=\"{version}\" />";

    /// <summary>
    /// The application's local ports, or the first pair when none were assigned.
    /// </summary>
    internal static (int Http, int Https) PortsOf(ApplicationContext context) => context.Ports ?? (LocalPorts.First, LocalPorts.First + 1);

    /// <summary>
    /// A PascalCase name in kebab case (e.g. <c>OrderHistory</c> becomes <c>order-history</c>).
    /// </summary>
    internal static string Kebab(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "-" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));

    /// <summary>
    /// A PascalCase application name as a title for its <paramref name="suffix"/> (e.g. <c>WebUi</c> becomes
    /// <c>Web UI</c>, <c>Orders</c> becomes <c>Orders UI</c>).
    /// </summary>
    internal static string Title(string name, string suffix)
    {
        var words = string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]) ? " " + c : c.ToString()))
            .Split(' ').Select(word => string.Equals(word, suffix, StringComparison.OrdinalIgnoreCase) ? suffix : word).ToList();
        if (!string.Equals(words[^1], suffix, StringComparison.Ordinal))
        {
            words.Add(suffix);
        }

        return string.Join(' ', words);
    }
}

/// <summary>The content of a generated <c>.csproj</c>.</summary>
internal sealed record ProjectSpec
{
    public string Sdk { get; init; } = "Microsoft.NET.Sdk";
    public bool InheritsBuildProperties { get; init; }
    public bool Exe { get; init; }
    public string? StartupObject { get; init; }
    public string? RootNamespace { get; init; }
    public string? PackageId { get; init; }
    public string? PackageVersion { get; init; }
    public bool Application { get; init; }
    public IReadOnlyList<string> Properties { get; init; } = [];
    public IReadOnlyList<string> ProjectReferences { get; init; } = [];
    public IReadOnlyList<(string Comment, IReadOnlyList<string> Items)> ItemGroups { get; init; } = [];
    public IReadOnlyList<(string Id, string? Version)> Packages { get; init; } = [];
    public string Targets { get; init; } = "";
}

/// <summary>A template's files: the application project's, and those it puts in the layer libraries.</summary>
internal sealed class ScaffoldFiles
{
    public Dictionary<string, string> App { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Dictionary<string, string>> Libraries { get; } = new(StringComparer.Ordinal);

    /// <summary>Adds a file to the application, or to <paramref name="layer"/>'s library when one is given.</summary>
    public void Add(string? layer, string path, string content)
    {
        if (layer is null)
        {
            App.Add(path, content);
        }
        else
        {
            if (!Libraries.TryGetValue(layer, out var files))
            {
                Libraries[layer] = files = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            files.Add(path, content);
        }
    }
}
