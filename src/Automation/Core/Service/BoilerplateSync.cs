using Anarchy.Toolkit.Automation.Core.Service.Preset;
using Anarchy.Toolkit.Automation.Core.Service.Preset.Exceptions;
using Anarchy.Toolkit.Automation.Helpers.Files;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Brings a bootstrapped solution's boilerplate in line with the packaged one: rewrites the content between the
/// <c>anarchy-toolkit</c> markers of managed files (<see cref="ManagedFiles"/>) and adds packaged files the solution lacks.
/// Content outside the markers, files without markers and the agent skills are never touched.
/// </summary>
/// <example>
/// <code language="csharp">
/// var plan = BoilerplateSync.Plan(root);
/// BoilerplateSync.Apply(root, plan, Console.WriteLine);
/// </code>
/// </example>
public static class BoilerplateSync
{
    /// <summary>What syncing does to one packaged file.</summary>
    public enum ChangeKind
    {
        /// <summary>The managed block is rewritten with the packaged content.</summary>
        UpdateBlock,

        /// <summary>The missing file is created from the packaged copy.</summary>
        Create,

        /// <summary>The file differs but has no managed block, so it is left as is; see the diff.</summary>
        Skip,

        /// <summary>
        /// The file is listed in the <c>boilerplate.preserve</c> preference, or is missing and only preserved files use
        /// it (see <see cref="Change.Note"/>), so it is never written.
        /// </summary>
        Preserved
    }

    /// <summary>The preference listing the solution-relative files (or folders ending with <c>/</c>) sync never writes.</summary>
    public const string PreservePreference = "boilerplate.preserve";

    /// <summary>One planned change.</summary>
    /// <param name="Path">The path relative to the solution root, with <c>/</c> separators.</param>
    /// <param name="Kind">What syncing does.</param>
    /// <param name="Diff">A unified diff from the solution's copy to the packaged one; empty for <see cref="ChangeKind.Create"/>.</param>
    public sealed record Change(string Path, ChangeKind Kind, string Diff)
    {
        /// <summary>Why the file is preserved when it is not listed itself, or <see langword="null"/>.</summary>
        public string? Note { get; init; }

        /// <summary>Whether <see cref="Apply"/> writes this change.</summary>
        public bool IsWritable => Kind is ChangeKind.UpdateBlock or ChangeKind.Create;
    }

    /// <summary>
    /// Plans the sync of the packaged files selected by <paramref name="paths"/> (packaged paths or folders; every
    /// file except the agent skills and the optional make target files the solution does not have when
    /// <see langword="null"/> or empty). Files already up to date are left out; files matching the
    /// <see cref="PreservePreference"/> of the solution's <c>.anarchy-toolkit.json</c> are reported as
    /// <see cref="ChangeKind.Preserved"/>, as are the files the solution's saved presets overwrite and
    /// the missing files that only preserved files use.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="paths">The packaged paths or folders to sync.</param>
    /// <returns>The changes, in path order.</returns>
    /// <exception cref="ArgumentException">Thrown when a path matches no packaged file.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the solution's preferences are invalid.</exception>
    public static IReadOnlyList<Change> Plan(string root, IReadOnlyCollection<string>? paths = null)
    {
        var isPreserved = PreservedFiles(root);
        var unused = BoilerplateCatalog.UnusedCompanions(isPreserved);
        Change PlanFile(BoilerplateCatalog.FileComparison file)
        {
            if (isPreserved(file.Path))
            {
                return new Change(file.Path, ChangeKind.Preserved, file.Diff);
            }

            if (file.Status == BoilerplateCatalog.FileStatus.Missing)
            {
                return unused.TryGetValue(file.Path, out var users)
                    ? new Change(file.Path, ChangeKind.Preserved, "") { Note = $"used only by the preserved {string.Join(", ", users)}" }
                    : new Change(file.Path, ChangeKind.Create, "");
            }

            return new Change(file.Path, Merge(root, file.Path) is null ? ChangeKind.Skip : ChangeKind.UpdateBlock, file.Diff);
        }

        return BoilerplateCatalog.Compare(root, paths, path => !isPreserved(path) && !unused.ContainsKey(path))
            .Where(file => file.Status != BoilerplateCatalog.FileStatus.Identical)
            .Select(PlanFile)
            .ToArray();
    }

    internal static Func<string, bool> PreservedFiles(string root)
    {
        var preserved = (AutomationPreferences.Read(root).Get<string[]>(PreservePreference) ?? [])
            .Select(path => path.Replace('\\', '/').Trim().TrimStart('/'))
            .Where(path => path.Length > 0 && path != "./")
            .Select(path => path.StartsWith("./", StringComparison.Ordinal) ? path[2..] : path)
            .Concat(SavedPresetOverwrites(root))
            .ToArray();
        return path => preserved.Any(entry => entry.EndsWith('/')
            ? path.StartsWith(entry, StringComparison.OrdinalIgnoreCase)
            : string.Equals(path, entry, StringComparison.OrdinalIgnoreCase));
    }

    private static IReadOnlyList<string> SavedPresetOverwrites(string root)
    {
        try { return PresetCatalog.OverwrittenFiles(PresetCatalog.LoadSaved(root)); }
        catch (Exception exception) when (exception is PresetNotFoundException or InvalidPresetException) { return []; }
    }

    /// <summary>
    /// Applies the <see cref="ChangeKind.UpdateBlock"/> and <see cref="ChangeKind.Create"/> changes of
    /// <paramref name="changes"/>, recomputed from the current files.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="changes">The changes to apply, from <see cref="Plan"/>.</param>
    /// <param name="log">Receives one message per file written.</param>
    public static void Apply(string root, IEnumerable<Change> changes, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(log);
        // Only publish Makefile includes after the selected target files have been written successfully.
        foreach (var change in changes.OrderBy(change => change.Path == "Makefile"))
        {
            var destination = BoilerplateCatalog.LocalPath(root, change.Path);
            switch (change.Kind)
            {
                case ChangeKind.UpdateBlock when Merge(root, change.Path) is { } merged:
                    File.WriteAllText(destination, merged);
                    log($"Synchronized the managed block of {change.Path}");
                    break;
                case ChangeKind.Create when !File.Exists(destination):
                    FileHelper.WriteNewText(destination, BoilerplateCatalog.ReadForSync(root, change.Path));
                    if (!OperatingSystem.IsWindows() && destination.EndsWith(".sh", StringComparison.Ordinal))
                    {
                        File.SetUnixFileMode(destination, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                            UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                    }

                    log($"Created {change.Path}");
                    break;
            }
        }
    }

    private static string? Merge(string root, string path)
    {
        var local = BoilerplateCatalog.LocalPath(root, path);
        if (!File.Exists(local) || ManagedFiles.Find(path) is null)
        {
            return null;
        }

        var existing = File.ReadAllText(local);
        if (MakeTargetFiles.IsSolutionOwned(path, existing))
        {
            return null;
        }

        return ManagedFiles.TryMerge(path, existing, BoilerplateCatalog.ReadForSync(root, path));
    }
}
