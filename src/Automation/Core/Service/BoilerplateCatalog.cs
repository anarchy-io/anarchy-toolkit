using Anarchy.Toolkit.Automation.Helpers.Files;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Reads the packaged boilerplate files without installing them, and compares them with a solution's copies, so a
/// developer or an agent can see what <see cref="SolutionScaffolder"/> would write before it writes anything.
/// </summary>
/// <example>
/// <code language="csharp">
/// foreach (var file in BoilerplateCatalog.Compare(root, ["Makefile", "scripts"]))
///     Console.WriteLine($"{file.Path}: {file.Status}");
/// </code>
/// </example>
public static class BoilerplateCatalog
{
    private const string ResourcePrefix = "Anarchy.Boilerplate/";

    /// <summary>Packaged files that only other packaged files use, each with the files using it.</summary>
    private static readonly IReadOnlyDictionary<string, string[]> CompanionUsers = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["scripts/console/banner-compact.sh"] = ["scripts/console/banner.sh"],
        ["scripts/console/banner-wide.sh"] = ["scripts/console/banner.sh"]
    };

    /// <summary>
    /// How a solution's copy of a packaged file compares with the packaged one.
    /// </summary>
    public enum FileStatus
    {
        /// <summary>The solution has no such file.</summary>
        Missing,

        /// <summary>The solution's file matches the packaged one, or already holds its managed block.</summary>
        Identical,

        /// <summary>The solution's file differs; see <see cref="FileComparison.Diff"/>.</summary>
        Different
    }

    /// <summary>
    /// The comparison of one packaged file.
    /// </summary>
    /// <param name="Path">The file's path relative to the solution root, with <c>/</c> separators.</param>
    /// <param name="Status">How the solution's copy compares.</param>
    /// <param name="Diff">A unified diff from the solution's copy to the packaged one; empty unless <see cref="FileStatus.Different"/>.</param>
    public sealed record FileComparison(string Path, FileStatus Status, string Diff);

    /// <summary>
    /// The paths of every packaged file, relative to the solution root, in ordinal order.
    /// </summary>
    /// <returns>The packaged paths, such as <c>Makefile</c> or <c>scripts/make/targets/agents.mk</c>.</returns>
    public static IReadOnlyList<string> List() => Resources().Select(resource => resource.Path).Order(StringComparer.Ordinal).ToArray();

    /// <summary>
    /// The text of a packaged file.
    /// </summary>
    /// <param name="path">A path returned by <see cref="List"/>; <c>\</c> separators are accepted.</param>
    /// <returns>The file's text, or <see langword="null"/> when no such file is packaged.</returns>
    public static string? Read(string path)
    {
        var normalized = Normalize(path);
        var resource = Resources().FirstOrDefault(resource => string.Equals(resource.Path, normalized, StringComparison.OrdinalIgnoreCase));
        if (resource.Name is null)
        {
            return null;
        }

        using var input = typeof(BoilerplateCatalog).Assembly.GetManifestResourceStream(resource.Name)!;
        using var reader = new StreamReader(input);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Compares the packaged files with the solution's copies. Managed files (<see cref="ManagedFiles"/>: the settings
    /// files, the Makefile, the make targets, the top-level scripts and <c>nuget.config</c>) are compared with what
    /// syncing their managed block would write, so the solution's own content outside the block never counts as a
    /// difference. A managed file without a block is compared whole.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="paths">
    /// Packaged paths or folders to compare (<c>scripts</c> covers every script); <see langword="null"/> or empty for
    /// every packaged file except the opt-in agent skills and the optional make target files the solution does not have
    /// (see <see cref="MakeTargetFiles"/>).
    /// </param>
    /// <returns>One comparison per selected packaged file, in path order.</returns>
    /// <exception cref="ArgumentException">Thrown when a path matches no packaged file.</exception>
    public static IReadOnlyList<FileComparison> Compare(string root, IReadOnlyCollection<string>? paths = null)
    {
        var canCreate = new Lazy<Func<string, bool>>(() => {
            try
            {
                var isPreserved = BoilerplateSync.PreservedFiles(root);
                return path => !isPreserved(path);
            }
            catch (InvalidOperationException)
            {
                // A read-only diff is still useful when invalid preferences prevent planning an upgrade.
                return _ => false;
            }
        });
        return Compare(root, paths, path => canCreate.Value(path));
    }

    internal static IReadOnlyList<FileComparison> Compare(string root, IReadOnlyCollection<string>? paths, Func<string, bool> canCreate)
    {
        var all = List();
        var explicitSelection = paths is { Count: > 0 };
        var selected = explicitSelection
            ? paths!.Select(Normalize).SelectMany(path => Select(all, path)).Distinct().ToArray()
            : all.Where(path => !path.StartsWith(".agents/", StringComparison.Ordinal)).ToArray();
        var selection = selected.ToHashSet(StringComparer.Ordinal);
        var optional = MakeTargetFiles.Optional.Select(file => $"{MakeTargetFiles.Folder}/{file}").ToHashSet(StringComparer.Ordinal);

        bool WillCreate(string path) => selection.Contains(path) && (explicitSelection || !optional.Contains(path)) &&
            !File.Exists(LocalPath(root, path)) && canCreate(path);

        return selected.Select(path => {
            var local = LocalPath(root, path);
            if (!File.Exists(local))
            {
                return new FileComparison(path, FileStatus.Missing, "");
            }

            var existing = File.ReadAllText(local);
            if (MakeTargetFiles.IsSolutionOwned(path, existing))
            {
                return new FileComparison(path, FileStatus.Identical, "");
            }

            var packaged = ReadForSync(root, path, WillCreate);
            var expected = ManagedFiles.TryMerge(path, existing, packaged) ?? packaged;

            return Normalized(existing) == Normalized(expected)
                ? new FileComparison(path, FileStatus.Identical, "")
                : new FileComparison(path, FileStatus.Different, UnifiedDiff.Create(path, existing, expected));
        }).Where(file => explicitSelection || file.Status != FileStatus.Missing || !optional.Contains(file.Path))
            .ToArray();

        static string Normalized(string text) => text.ReplaceLineEndings("\n");
    }

    internal static string ReadForSync(string root, string path, Func<string, bool>? willCreate = null)
    {
        var packaged = Read(path)!;
        return path == "Makefile" ? MakeTargetFiles.PruneIncludes(packaged, file => {
            var target = $"{MakeTargetFiles.Folder}/{file}";
            return File.Exists(Path.Combine(root, target)) || willCreate?.Invoke(target) == true;
        }) : packaged;
    }

    internal static string LocalPath(string root, string path) =>
        FileHelper.ExistingEntryPath(Path.GetDirectoryName(Path.Combine(root, path))!, Path.GetFileName(path));

    /// <summary>The packaged files that nothing uses once the <paramref name="isReplaced"/> files are the solution's own.</summary>
    /// <param name="isReplaced">Whether the solution keeps its own copy of a packaged path.</param>
    /// <returns>Each unused companion, with the replaced files that used it.</returns>
    internal static IReadOnlyDictionary<string, string[]> UnusedCompanions(Func<string, bool> isReplaced) =>
        CompanionUsers.Where(companion => companion.Value.All(isReplaced))
            .ToDictionary(companion => companion.Key, companion => companion.Value, StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> Select(IReadOnlyList<string> all, string path)
    {
        var matches = all.Where(item => string.Equals(item, path, StringComparison.OrdinalIgnoreCase) ||
                                        item.StartsWith(path.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.Length > 0 ? matches : throw new ArgumentException($"No packaged boilerplate file '{path}'.");
    }

    private static string Normalize(string path) => path.Replace('\\', '/').Trim().TrimStart('/');

    internal static IEnumerable<(string Name, string Path)> Resources() =>
        typeof(BoilerplateCatalog).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(name => (name, name[ResourcePrefix.Length..].Replace('\\', '/')));
}
