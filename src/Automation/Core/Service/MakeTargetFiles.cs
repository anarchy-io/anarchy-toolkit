using Anarchy.Toolkit.Automation.Helpers.Files;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// The packaged make target files (<c>scripts/make/targets/*.mk</c>) a solution gets: only the ones relevant to it. Every
/// solution gets the common files (compilation, code quality, installation, utilities, Docker, agent skills); the
/// others come with what needs them:
/// <list type="bullet">
/// <item><see cref="Apps"/> (running applications, local settings) with the first application;</item>
/// <item><see cref="AppsMonorepo"/> (running several applications) with the first application of a monorepo;</item>
/// <item><see cref="Container"/> with the first container application;</item>
/// <item><see cref="MockServer"/> with the mock server host;</item>
/// <item><see cref="Packaging"/> and <see cref="Packages"/> (pack, release, package hierarchy, API reference) in a
/// package monorepo.</item>
/// </list>
/// The packaged <c>Makefile</c> includes every file; installing it drops the includes of the files the solution does
/// not have (see <see cref="PruneIncludes(string)"/>).
/// </summary>
public static partial class MakeTargetFiles
{
    /// <summary>The folder of the packaged make target files, relative to the solution root.</summary>
    public const string Folder = "scripts/make/targets";

    /// <summary>Running applications and generating their local settings.</summary>
    public const string Apps = "apps.mk";

    /// <summary>Running several applications at once.</summary>
    public const string AppsMonorepo = "apps-monorepo.mk";

    /// <summary>Publishing applications as container images.</summary>
    public const string Container = "container.mk";

    /// <summary>Running the mock server and the tests against it.</summary>
    public const string MockServer = "mock-server.mk";

    /// <summary>Packing, publishing and releasing packages.</summary>
    public const string Packaging = "packaging.mk";

    /// <summary>The package hierarchy check and the API reference.</summary>
    public const string Packages = "packages.mk";

    /// <summary>The optional target files: those only some solutions get.</summary>
    public static IReadOnlyList<string> Optional { get; } = [Apps, AppsMonorepo, Container, MockServer, Packaging, Packages];

    /// <summary>
    /// The boilerplate selectors that leave out the optional target files a new solution does not get yet: all but the
    /// packaging ones in a package monorepo. The others are added with what needs them (see <see cref="Ensure"/>).
    /// </summary>
    /// <param name="packages">Whether the solution is a package monorepo.</param>
    /// <returns>The paths to exclude, e.g. <c>scripts/make/targets/apps.mk</c>.</returns>
    public static IReadOnlyList<string> Excluded(bool packages) =>
        Optional.Where(file => !packages || file is not (Packaging or Packages)).Select(file => $"{Folder}/{file}").ToArray();

    /// <summary>
    /// Drops the <c>include $(SCRIPTS_DIR)/make/targets/&lt;file&gt;.mk</c> lines of the files
    /// <paramref name="exists"/> rejects.
    /// </summary>
    /// <param name="makefile">The Makefile's text.</param>
    /// <param name="exists">Whether the solution has a target file, given its name (e.g. <c>apps.mk</c>).</param>
    /// <returns>The Makefile without those includes.</returns>
    public static string PruneIncludes(string makefile, Func<string, bool> exists) =>
        IncludeLine().Replace(makefile, match => exists(match.Groups["file"].Value) ? match.Value : "");

    /// <summary>
    /// Drops the includes of the target files missing from <paramref name="root"/>'s <c>Makefile</c>, when it holds the
    /// managed block; a Makefile without the block is the solution's own and is left alone.
    /// </summary>
    /// <param name="root">The solution root.</param>
    public static void PruneIncludes(string root)
    {
        var makefile = Path.Combine(root, "Makefile");
        if (!File.Exists(makefile)) return;
        var text = File.ReadAllText(makefile);
        if (!FileHelper.HasManagedBlock(text, ManagedBlockSyntax.Hash)) return;
        var pruned = PruneIncludes(text, file => File.Exists(Path.Combine(root, Folder, file)));
        if (pruned != text) File.WriteAllText(makefile, pruned);
    }

    /// <summary>
    /// Adds the packaged target <paramref name="files"/> a solution lacks and includes them in its <c>Makefile</c>, by
    /// syncing its managed block, then refreshes the commands of the agent skills in <c>.agents/skills</c>, if any. A
    /// solution without the packaged scripts, or whose Makefile has no managed block, is left alone.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="files">The target file names, e.g. <c>container.mk</c>.</param>
    /// <param name="log">Receives progress messages; <see langword="null"/> discards them.</param>
    public static void Ensure(string root, IEnumerable<string> files, Action<string>? log = null)
    {
        var report = log ?? (_ => { });
        var makefile = Path.Combine(root, "Makefile");
        var folder = Path.Combine(root, Folder);
        if (!Directory.Exists(folder) || !File.Exists(makefile)) return;
        var existing = File.ReadAllText(makefile);
        if (!FileHelper.HasManagedBlock(existing, ManagedBlockSyntax.Hash)) return;

        var added = false;
        foreach (var file in files.Distinct(StringComparer.Ordinal))
        {
            var path = Path.Combine(folder, file);
            if (File.Exists(path) || BoilerplateCatalog.Read($"{Folder}/{file}") is not { } packaged) continue;
            FileHelper.WriteNewText(path, packaged);
            report($"Added the {file} make targets");
            added = true;
        }
        if (!added) return;

        var merged = ManagedFiles.TryMerge("Makefile", existing, BoilerplateCatalog.Read("Makefile")!) ?? existing;
        var pruned = PruneIncludes(merged, file => File.Exists(Path.Combine(folder, file)));
        if (pruned != existing) File.WriteAllText(makefile, pruned);
        SyncSkills(root, report);
    }

    /// <summary>
    /// Refreshes the commands blocks of the agent skills in <c>.agents/skills</c> from the solution's make targets, when
    /// the folder exists.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="log">Receives progress messages; <see langword="null"/> discards them.</param>
    public static void SyncSkills(string root, Action<string>? log = null)
    {
        var skills = Path.Combine(root, AgentSkillTasks.DefaultDirectory);
        if (!Directory.Exists(skills)) return;
        var solution = Directory.EnumerateFiles(root, "*.sln*", SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal).FirstOrDefault();
        var prefix = AutomationPreferences.Read(root).Get<string>("agentSkills.prefix")
                     ?? AgentSkillTasks.ToSkillName(solution is null ? "solution" : Path.GetFileNameWithoutExtension(solution));
        AgentSkillTasks.Sync([skills], AgentSkillTasks.ReadMakeTargets(root, prefix), log);
    }

    [GeneratedRegex(@"^include \$\(SCRIPTS_DIR\)/make/targets/(?<file>[^/\s]+\.mk)[ \t]*\r?\n", RegexOptions.Multiline)]
    private static partial Regex IncludeLine();
}
