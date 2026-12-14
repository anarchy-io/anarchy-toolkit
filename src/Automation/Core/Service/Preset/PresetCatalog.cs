using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Service.Preset.Exceptions;
using Anarchy.Toolkit.Automation.Helpers.Files;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Automation.Core.Service.Preset;

/// <summary>
/// Finds and reads presets, and turns them, with the solution's preferences, into what the generators add
/// (<see cref="ScaffoldExtras"/>).
/// </summary>
/// <remarks>
/// A reference is a folder holding <see cref="PresetManifest.FileName"/> (relative to the directory given), or a
/// package id with an optional <c>@version</c>, read from the NuGet global packages folder (<c>NUGET_PACKAGES</c>, else
/// <c>~/.nuget/packages</c>): the manifest at the package root or in its <c>preset</c> folder. Without a version the
/// highest one there is used. The catalog never downloads anything and never reads credentials.
/// </remarks>
public static class PresetCatalog
{
    /// <summary>The preference listing the presets of a solution.</summary>
    public const string PresetsPreference = "presets";

    /// <summary>The preference listing the Parameter Store paths.</summary>
    public const string ParameterStorePathsPreference = "aws.parameterStorePaths";

    /// <summary>The preference turning the heartbeat of scaffolded jobs on or off.</summary>
    public const string HeartbeatPreference = "workers.heartbeat";

    /// <summary>The preference selecting how workers serve their health endpoints.</summary>
    public const string WorkerHealthPreference = "workers.health";

    private static readonly JsonSerializerOptions Options = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Reads the preset <paramref name="reference"/> points to.</summary>
    /// <param name="reference">A folder, or a package id with an optional <c>@version</c>.</param>
    /// <param name="baseDirectory">The directory a relative folder is resolved against.</param>
    /// <param name="packagesRoot">The NuGet global packages folder; <see langword="null"/> for the default one.</param>
    /// <returns>The manifest.</returns>
    /// <exception cref="PresetNotFoundException">Thrown when nothing matches <paramref name="reference"/>.</exception>
    /// <exception cref="InvalidPresetException">Thrown when the manifest cannot be read or has no id.</exception>
    public static PresetManifest Load(string reference, string baseDirectory, string? packagesRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        var directory = Locate(reference, baseDirectory, packagesRoot) ?? throw new PresetNotFoundException(reference);
        var path = Path.Combine(directory, PresetManifest.FileName);
        PresetManifest? manifest;
        try { manifest = JsonSerializer.Deserialize<PresetManifest>(File.ReadAllText(path), Options); }
        catch (JsonException exception) { throw new InvalidPresetException(path, exception.Message, exception); }
        if (manifest is null || string.IsNullOrWhiteSpace(manifest.Id))
        {
            throw new InvalidPresetException(path, "it has no id.");
        }

        return manifest with { Directory = directory };
    }

    /// <summary>Reads the presets saved in the preferences of the solution at <paramref name="root"/>.</summary>
    /// <param name="root">The solution directory, which relative folders are resolved against.</param>
    /// <returns>The presets, in order; empty when none is saved.</returns>
    public static IReadOnlyList<PresetManifest> LoadSaved(string root) =>
        (AutomationPreferences.Read(root).Get<string[]>(PresetsPreference) ?? []).Select(reference => Load(reference, PhysicalPath.Resolve(root))).ToArray();

    /// <summary>The preferences the presets set, merged in order (a later preset wins key by key).</summary>
    /// <param name="presets">The presets.</param>
    /// <returns>The <c>section.key</c> edits, as JSON values.</returns>
    public static IReadOnlyDictionary<string, string?> Preferences(IEnumerable<PresetManifest> presets)
    {
        var edits = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var preset in presets)
        {
            foreach (var (section, values) in preset.Preferences ?? [])
            {
                foreach (var (key, value) in values as JsonObject ?? [])
                {
                    edits[$"{section}.{key}"] = value?.ToJsonString();
                }
            }
        }

        return edits;
    }

    /// <summary>
    /// The solution's <c>boilerplate.preserve</c> entries followed by the presets' own that are not already listed.
    /// </summary>
    /// <param name="existing">The entries the solution lists.</param>
    /// <param name="presets">The presets.</param>
    /// <returns>The merged entries, or <see langword="null"/> when the presets add none.</returns>
    public static IReadOnlyList<string>? Preserved(IReadOnlyCollection<string>? existing, IEnumerable<PresetManifest> presets)
    {
        var merged = (existing ?? []).ToList();
        static string Normalize(string path)
        {
            var normalized = path.Replace('\\', '/').Trim().TrimStart('/');
            return normalized.StartsWith("./", StringComparison.Ordinal) ? normalized[2..] : normalized;
        }
        var known = new HashSet<string>(merged.Select(Normalize), StringComparer.OrdinalIgnoreCase);
        var added = false;
        foreach (var entry in presets.SelectMany(preset => preset.Preserve).Where(entry => !string.IsNullOrWhiteSpace(entry)))
        {
            if (known.Add(Normalize(entry)))
            {
                merged.Add(entry.Trim());
                added = true;
            }
        }

        return added ? merged : null;
    }

    /// <summary>What the solution's preferences and <paramref name="presets"/> add to generated applications.</summary>
    /// <param name="preferences">The solution's preferences, presets' preferences included.</param>
    /// <param name="presets">The presets, in order.</param>
    /// <returns>The extras.</returns>
    public static ScaffoldExtras Extras(AutomationPreferences preferences, IReadOnlyList<PresetManifest> presets)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(presets);
        var packages = presets.SelectMany(preset => preset.Packages)
            .GroupBy(pair => pair.Key.ToLowerInvariant())
            .ToDictionary(group => group.Key, group => (IReadOnlyList<PresetPackage>)group.SelectMany(pair => pair.Value).ToArray());
        return new ScaffoldExtras
        {
            Modules = Combine(presets.Select(preset => preset.Modules)),
            HostBuilderHooks = Combine(presets.Select(preset => preset.HostBuilderHooks)),
            ParameterStorePaths = preferences.Get<string[]>(ParameterStorePathsPreference),
            Heartbeat = preferences.Get<bool?>(HeartbeatPreference) ?? true,
            Packages = packages
        };
    }

    /// <summary>The extras of the solution at <paramref name="root"/>: its preferences and saved presets.</summary>
    /// <param name="root">The solution directory.</param>
    /// <returns>The extras.</returns>
    public static ScaffoldExtras ExtrasOf(string root) => Extras(AutomationPreferences.Read(root), LoadSaved(root));

    /// <summary>The build host contribution of the presets, combined in order (the last base type wins).</summary>
    /// <param name="presets">The presets.</param>
    /// <returns>The combined contribution.</returns>
    public static PresetBuild Build(IEnumerable<PresetManifest> presets)
    {
        var builds = presets.Select(preset => preset.Build).ToArray();
        return new PresetBuild
        {
            Packages = builds.SelectMany(build => build.Packages).DistinctBy(package => package.Id, StringComparer.OrdinalIgnoreCase).ToArray(),
            BaseType = builds.LastOrDefault(build => build.BaseType is not null)?.BaseType,
            Interfaces = builds.SelectMany(build => build.Interfaces).Distinct(StringComparer.Ordinal).ToArray(),
            Usings = builds.SelectMany(build => build.Usings).Distinct(StringComparer.Ordinal).ToArray()
        };
    }

    /// <summary>The solution-relative files the presets overwrite (<see cref="PresetFile.Overwrite"/>), with <c>/</c> separators.</summary>
    /// <param name="presets">The presets.</param>
    /// <returns>The targets.</returns>
    public static IReadOnlyList<string> OverwrittenFiles(IEnumerable<PresetManifest> presets) =>
        presets.SelectMany(preset => preset.Boilerplate).Where(file => file.Overwrite)
            .Select(file => file.Target.Replace('\\', '/').TrimStart('/'))
            .Select(path => path.StartsWith("./", StringComparison.Ordinal) ? path[2..] : path)
            .ToArray();

    /// <summary>
    /// Copies the presets' boilerplate files into <paramref name="root"/>, keeping files that exist unless the preset
    /// marks them to overwrite.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="presets">The presets.</param>
    /// <param name="log">Receives a line per file.</param>
    public static void CopyFiles(string root, IEnumerable<PresetManifest> presets, Action<string>? log = null)
    {
        foreach (var preset in presets)
        {
            foreach (var file in preset.Boilerplate)
            {
                var source = Path.GetFullPath(Path.Combine(preset.Directory, file.Source));
                var target = Path.GetFullPath(Path.Combine(root, file.Target));
                if (!target.StartsWith(Path.GetFullPath(root), StringComparison.Ordinal))
                {
                    throw new InvalidPresetException(Path.Combine(preset.Directory, PresetManifest.FileName), $"{file.Target} is outside the solution.");
                }

                var exists = File.Exists(target);
                if (exists && !file.Overwrite) { log?.Invoke($"Keep: {file.Target}"); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target, file.Overwrite);
                log?.Invoke($"{(exists ? "Overwrite" : "Create")}: {file.Target} (from {preset.Id})");
            }
        }
    }

    /// <summary>
    /// Copies the presets' skills (each a folder with a <c>SKILL.md</c>) into <paramref name="skillsDirectory"/>,
    /// keeping skills that exist.
    /// </summary>
    /// <param name="skillsDirectory">The solution's skills directory.</param>
    /// <param name="presets">The presets.</param>
    /// <param name="log">Receives a line per skill.</param>
    public static void InstallSkills(string skillsDirectory, IEnumerable<PresetManifest> presets, Action<string>? log = null)
    {
        foreach (var preset in presets.Where(preset => preset.Skills is not null))
        {
            var source = Path.Combine(preset.Directory, preset.Skills!);
            if (!Directory.Exists(source))
            {
                continue;
            }

            foreach (var skill in Directory.EnumerateDirectories(source))
            {
                var target = Path.Combine(skillsDirectory, Path.GetFileName(skill));
                if (Directory.Exists(target)) { log?.Invoke($"Keep: {target}"); continue; }
                foreach (var file in Directory.EnumerateFiles(skill, "*", SearchOption.AllDirectories))
                {
                    var destination = Path.Combine(target, Path.GetRelativePath(skill, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(file, destination);
                }
                log?.Invoke($"Installed the {Path.GetFileName(skill)} skill from {preset.Id}");
            }
        }
    }

    private static string? Locate(string reference, string baseDirectory, string? packagesRoot)
    {
        var candidate = Path.GetFullPath(reference, baseDirectory);
        if (File.Exists(candidate) && Path.GetFileName(candidate) == PresetManifest.FileName)
        {
            return Path.GetDirectoryName(candidate);
        }

        if (File.Exists(Path.Combine(candidate, PresetManifest.FileName)))
        {
            return candidate;
        }

        var (id, version) = reference.Split('@', 2) is [var name, var pinned] ? (name, pinned) : (reference, null);
        var packages = packagesRoot ?? (Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } configured
            ? configured
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages"));
        var package = Path.Combine(packages, id.ToLowerInvariant());
        if (!Directory.Exists(package))
        {
            return null;
        }

        var versionDirectory = version is not null
            ? Path.Combine(package, version.ToLowerInvariant())
            : Directory.EnumerateDirectories(package).OrderBy(path => ParseVersion(Path.GetFileName(path))).LastOrDefault();
        if (versionDirectory is null)
        {
            return null;
        }

        return new[] { versionDirectory, Path.Combine(versionDirectory, "preset") }
            .FirstOrDefault(path => File.Exists(Path.Combine(path, PresetManifest.FileName)));
    }

    private static Version ParseVersion(string value) =>
        Version.TryParse(value.Split(['-', '+'])[0], out var version) ? version : new Version(0, 0);

    private static PresetCode Combine(IEnumerable<PresetCode> parts)
    {
        var all = parts.ToArray();
        return new PresetCode
        {
            Usings = all.SelectMany(part => part.Usings).Distinct(StringComparer.Ordinal).ToArray(),
            Lines = all.SelectMany(part => part.Lines).ToArray()
        };
    }
}
