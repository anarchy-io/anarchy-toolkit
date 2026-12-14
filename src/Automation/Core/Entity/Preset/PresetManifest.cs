using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Anarchy.Toolkit.Automation.Core.Entity.Preset;

/// <summary>
/// A preset's manifest (<c>anarchy-preset.json</c>): the preferences, package sources, packages, module and host
/// builder lines, build host contribution, files and skills a company layer adds to bootstrapped solutions.
/// </summary>
/// <remarks>
/// Every part is optional. A preset never carries credentials: package sources are written without them, and
/// authentication stays the developer's (for example a <c>dotnet nuget</c> credential provider).
/// </remarks>
public sealed record PresetManifest
{
    /// <summary>The manifest file name.</summary>
    public const string FileName = "anarchy-preset.json";

    /// <summary>The preset's id, such as <c>Acme.Toolkit.Preset</c>.</summary>
    [JsonPropertyName("id")] public string Id { get; init; } = "";

    /// <summary>The preset's version, for information.</summary>
    [JsonPropertyName("version")] public string? Version { get; init; }

    /// <summary>
    /// Preferences merged into <c>.anarchy-toolkit.json</c>, section by section (for example <c>layering.layers</c>,
    /// <c>scaffolding.rootNamespace</c>, <c>aws.parameterStorePaths</c>, <c>workers.heartbeat</c>).
    /// </summary>
    [JsonPropertyName("preferences")] public JsonObject? Preferences { get; init; }

    /// <summary>NuGet sources and the package patterns mapped to them, written into <c>nuget.config</c>'s managed block.</summary>
    [JsonPropertyName("sources")] public IReadOnlyList<PresetSource> Sources { get; init; } = [];

    /// <summary>
    /// Package references per application kind: <c>all</c>, <c>api</c>, <c>job</c> or <c>ui</c>; versions go to
    /// <c>Directory.Packages.props</c>.
    /// </summary>
    [JsonPropertyName("packages")]
    public IReadOnlyDictionary<string, IReadOnlyList<PresetPackage>> Packages { get; init; } =
        new Dictionary<string, IReadOnlyList<PresetPackage>>();

    /// <summary>
    /// Module expressions (such as <c>new ModuleAcmeTelemetry()</c>) applied with <c>UseModule</c> before the toolkit's
    /// modules, with the <c>using</c> directives they need.
    /// </summary>
    [JsonPropertyName("modules")] public PresetCode Modules { get; init; } = new();

    /// <summary>
    /// Statements written into every generated entry point's host-builder hook, where <c>builder</c> is the host's
    /// builder: override bodies for jobs, workers and Lambda, delegates for the local and container web hosts.
    /// </summary>
    [JsonPropertyName("hostBuilderHooks")] public PresetCode HostBuilderHooks { get; init; } = new();

    /// <summary>What the preset adds to the generated build host (<c>build/_build.csproj</c> and <c>Build.cs</c>).</summary>
    [JsonPropertyName("build")] public PresetBuild Build { get; init; } = new();

    /// <summary>Extra files copied into the solution.</summary>
    [JsonPropertyName("boilerplate")] public IReadOnlyList<PresetFile> Boilerplate { get; init; } = [];

    /// <summary>
    /// Solution-relative files (or folders ending with <c>/</c>) boilerplate synchronization never rewrites, added to
    /// the solution's <c>boilerplate.preserve</c> preference at bootstrap when not already listed.
    /// </summary>
    [JsonPropertyName("preserve")] public IReadOnlyList<string> Preserve { get; init; } = [];

    /// <summary>A folder of agent skills, relative to the preset, installed next to the toolkit's skills.</summary>
    [JsonPropertyName("skills")] public string? Skills { get; init; }

    /// <summary>The folder the manifest was read from.</summary>
    [JsonIgnore] public string Directory { get; init; } = "";
}

/// <summary>A NuGet source and the package patterns resolved from it.</summary>
/// <param name="Key">The source's key.</param>
/// <param name="Url">The source's URL.</param>
/// <param name="Patterns">The package id patterns mapped to the source (<c>packageSourceMapping</c>).</param>
public sealed record PresetSource(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("patterns")] IReadOnlyList<string> Patterns);

/// <summary>A package reference.</summary>
/// <param name="Id">The package id.</param>
/// <param name="Version">The version written to <c>Directory.Packages.props</c>.</param>
public sealed record PresetPackage(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("version")] string Version);

/// <summary>Code lines and the <c>using</c> directives they need.</summary>
public sealed record PresetCode
{
    /// <summary>The namespaces to import.</summary>
    [JsonPropertyName("usings")] public IReadOnlyList<string> Usings { get; init; } = [];

    /// <summary>The lines.</summary>
    [JsonPropertyName("lines")] public IReadOnlyList<string> Lines { get; init; } = [];
}

/// <summary>A preset's contribution to the build host.</summary>
public sealed record PresetBuild
{
    /// <summary>Packages referenced by <c>build/_build.csproj</c>.</summary>
    [JsonPropertyName("packages")] public IReadOnlyList<PresetPackage> Packages { get; init; } = [];

    /// <summary>The base type of the generated <c>Build</c> class; <c>AnarchyBuild</c> when not set.</summary>
    [JsonPropertyName("baseType")] public string? BaseType { get; init; }

    /// <summary>Extra component interfaces of the <c>Build</c> class, such as <c>IContainerBuild</c>.</summary>
    [JsonPropertyName("interfaces")] public IReadOnlyList<string> Interfaces { get; init; } = [];

    /// <summary>Extra <c>using</c> directives of <c>Build.cs</c>.</summary>
    [JsonPropertyName("usings")] public IReadOnlyList<string> Usings { get; init; } = [];
}

/// <summary>A file the preset copies into the solution.</summary>
/// <param name="Source">The file, relative to the preset.</param>
/// <param name="Target">The destination, relative to the solution root.</param>
/// <param name="Overwrite">
/// Whether the file replaces one that exists, such as a packaged boilerplate file, and that boilerplate
/// synchronization then leaves alone; otherwise an existing file is kept.
/// </param>
public sealed record PresetFile(
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("target")] string Target,
    [property: JsonPropertyName("overwrite")] bool Overwrite = false);
