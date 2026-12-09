using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Helpers.Files;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Writes an Anarchy automation host powered by Fallout (<c>build/_build.csproj</c> and its entry point);
/// a null version leaves the package unversioned, for central package management.
/// </summary>
public static class BuildHostScaffolder
{
    private static readonly HashSet<string> CSharpKeywords = new(("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' '), StringComparer.Ordinal);

    /// <summary>
    /// Writes <c>build/_build.csproj</c>, <c>build/Build.cs</c> and, unless it exists, <c>build/README.md</c>; the <c>Build</c> class implements the toolkit's
    /// standard build components (NuGet, layering, dependency map, upgrades, Git hooks, boilerplate and Docker) and
    /// the <c>IBuildTelemetry</c> bridge that lets the solution add its own sinks to the build logs.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="automationBuildVersion">
    /// The version of <c>Anarchy.Toolkit.Automation.Build</c>, or <see langword="null"/> under central package management.
    /// </param>
    /// <exception cref="System.IO.IOException">Thrown when <c>build/_build.csproj</c> or <c>build/Build.cs</c> already exists.</exception>
    public static void Create(string root, string? automationBuildVersion) => Create(root, automationBuildVersion, null);

    /// <summary>Writes the build host with a namespace derived from the solution name.</summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="automationBuildVersion">The build package version, or null under central package management.</param>
    /// <param name="solutionName">The solution's namespace prefix, or null to use <c>Build</c>.</param>
    public static void Create(string root, string? automationBuildVersion, string? solutionName) =>
        Create(root, automationBuildVersion, solutionName, null);

    /// <summary>
    /// Writes the build host with a namespace derived from <paramref name="solutionName"/> and a preset's
    /// contribution: extra package references, the base type of <c>Build</c> and extra component interfaces.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="automationBuildVersion">The build package version, or null under central package management.</param>
    /// <param name="solutionName">The solution's namespace root, or null to use <c>Build</c>.</param>
    /// <param name="build">The presets' contribution; <see langword="null"/> for none.</param>
    public static void Create(string root, string? automationBuildVersion, string? solutionName, PresetBuild? build)
    {
        var rootNamespace = solutionName is null ? "Build" : BuildNamespace(solutionName);
        var packages = new[] { ApplicationTemplates.PackageReference(ToolkitPackageVersions.AutomationBuild, automationBuildVersion) }
            .Concat((build?.Packages ?? []).Select(package =>
                ApplicationTemplates.PackageReference(package.Id, automationBuildVersion is null ? null : package.Version)));
        FileHelper.WriteNewText(Path.Combine(root, "build", "_build.csproj"), TemplateFiles.Render("Build/_build.csproj", new Dictionary<string, string>
        {
            ["Namespace"] = rootNamespace,
            ["PackageReferences"] = string.Concat(packages.Select(package => $"    {package}\n"))
        }));
        FileHelper.WriteNewText(Path.Combine(root, "build", "Build.cs"), TemplateFiles.Render("Build/Build.cs", new Dictionary<string, string>
        {
            ["Usings"] = string.Concat((build?.Usings ?? []).Select(ns => $"\nusing {ns};")),
            ["Namespace"] = rootNamespace,
            ["BaseType"] = build?.BaseType ?? "AnarchyBuild",
            ["Interfaces"] = RenderInterfaces(BuildComponentInterfaces.WithoutImplied(StandardInterfaces.Concat(build?.Interfaces ?? [])))
        }));
        CreateReadme(root);
    }

    /// <summary>
    /// Writes <c>build/README.md</c>, explaining that the build host only runs the build and is excluded from the
    /// solution builds, unless the file already exists.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <returns>Whether the file was written.</returns>
    public static bool CreateReadme(string root)
    {
        var path = Path.Combine(root, "build", "README.md");
        if (File.Exists(path))
        {
            return false;
        }

        FileHelper.WriteNewText(path, TemplateFiles.Render("Build/README.md"));
        return true;
    }

    private static readonly string[] StandardInterfaces =
    [
        "INuGetBuild", "ILayeringBuild", "IDependencyMapBuild", "IDependencyUpgradeBuild", "IGitHooksBuild",
        "IBoilerplateBuild", "IDockerBuild", "IAgentSkillsBuild", "IBuildTelemetry"
    ];

    private static string RenderInterfaces(IReadOnlyList<string> interfaces) => string.Join(",\n                       ",
        interfaces.Chunk(4).Select(line => string.Join(", ", line)));

    private static string BuildNamespace(string solutionName) => string.Join('.', solutionName.Split('.').Select(segment => {
        var identifier = new string(segment.Select(character => char.IsLetterOrDigit(character) || character == '_' ? character : '_').ToArray());
        if (identifier.Length == 0 || char.IsDigit(identifier[0]) || CSharpKeywords.Contains(identifier))
        {
            identifier = "_" + identifier;
        }

        return identifier;
    }).Append("Build"));
}
