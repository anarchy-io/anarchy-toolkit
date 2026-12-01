using Anarchy.Toolkit.Automation.Core.Entity.Preset;

namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// What the solution's preferences and presets add to every generated application: module and host-builder lines,
/// the Systems Manager source, the heartbeat, worker health and extra packages.
/// </summary>
public sealed record ScaffoldExtras
{
    /// <summary>Nothing added: the toolkit's own output.</summary>
    public static ScaffoldExtras None { get; } = new();

    /// <summary>Module expressions applied with <c>UseModule</c> before the toolkit's modules, and their usings.</summary>
    public PresetCode Modules { get; init; } = new();

    /// <summary>
    /// Whether the modules are applied through the shared <c>ModuleLibraryComposition</c> of the Bootstrap library
    /// instead of one line each in every startup.
    /// </summary>
    public bool ModulesInLibrary { get; init; }

    /// <summary>The namespace of <c>ModuleLibraryComposition</c> when <see cref="ModulesInLibrary"/>.</summary>
    public string? LibraryCompositionNamespace { get; init; }

    /// <summary>Statements written into every entry point's host-builder hook, and their usings.</summary>
    public PresetCode HostBuilderHooks { get; init; } = new();

    /// <summary>
    /// The Parameter Store paths of applications that reference <c>Bootstrap.Aws</c>; <see langword="null"/> for the
    /// path derived from the application name.
    /// </summary>
    public IReadOnlyList<string>? ParameterStorePaths { get; init; }

    /// <summary>Whether jobs register the heartbeat; on by default.</summary>
    public bool Heartbeat { get; init; } = true;

    /// <summary>Extra packages per application kind (<c>all</c>, <c>api</c>, <c>job</c>, <c>ui</c>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<PresetPackage>> Packages { get; init; } =
        new Dictionary<string, IReadOnlyList<PresetPackage>>();

    /// <summary>The extra packages of <paramref name="kind"/>: the <c>all</c> ones, then the kind's.</summary>
    /// <param name="kind">The application kind.</param>
    /// <returns>The packages, without duplicate ids.</returns>
    public IReadOnlyList<PresetPackage> PackagesFor(ApplicationKind kind)
    {
        var key = kind.ToString().ToLowerInvariant();
        return (Packages.TryGetValue("all", out var all) ? all : [])
            .Concat(Packages.TryGetValue(key, out var own) ? own : [])
            .DistinctBy(package => package.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
