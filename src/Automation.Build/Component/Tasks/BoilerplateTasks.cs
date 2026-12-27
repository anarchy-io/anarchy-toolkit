using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Serilog;

namespace Anarchy.Toolkit.Automation.Build.Component.Tasks;

/// <summary>
/// Creates a minimal solution and installs the packaged build scripts without replacing existing files.
/// See <see cref="SolutionScaffolder"/> in <c>Anarchy.Toolkit.Automation</c>.
/// </summary>
/// <remarks>
/// Progress is logged through Serilog. Used by <see cref="IBoilerplateBuild.SetupBoilerplate"/>.
/// </remarks>
/// <example>
/// <code language="csharp">
/// BoilerplateTasks.Create(RootDirectory, "Shop", new BoilerplateOptions { Exclude = "samples,docs" });
/// </code>
/// </example>
public static class BoilerplateTasks
{
    /// <summary>
    /// Creates the starter solution in <paramref name="root"/> with every scaffold item.
    /// </summary>
    /// <param name="root">The directory to create the solution in.</param>
    /// <param name="solutionName">The name of the solution, or <see langword="null"/> to let the scaffolder choose its default.</param>
    public static void Create(string root, string? solutionName) => Create(root, solutionName, new BoilerplateOptions());

    /// <summary>
    /// Creates the starter solution in <paramref name="root"/> with the scaffold items selected by
    /// <paramref name="options"/>.
    /// </summary>
    /// <param name="root">The directory to create the solution in.</param>
    /// <param name="solutionName">The name of the solution, or <see langword="null"/> to let the scaffolder choose its default.</param>
    /// <param name="options">The items to include or exclude, and whether to append to existing files.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is <c>null</c>.</exception>
    public static void Create(string root, string? solutionName, BoilerplateOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        SolutionScaffolder.Create(root, solutionName, new ScaffoldOptions
        {
            Items = options.Items,
            Exclude = options.Exclude,
            SkillDirectories = options.SkillDirectories,
            AppendExisting = options.AppendExisting,
            DryRun = options.DryRun,
            Log = message => Log.Information("{Message}", message)
        });
    }

    /// <summary>
    /// Logs how the solution's copies of the packaged files differ from the packaged ones, as unified diffs; see
    /// <see cref="BoilerplateCatalog.Compare"/>.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="paths">Comma-separated packaged paths or folders; <see langword="null"/> for every file but the agent skills.</param>
    /// <returns>The number of files that are missing or differ.</returns>
    public static int Diff(string root, string? paths)
    {
        var selected = paths?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var comparisons = BoilerplateCatalog.Compare(root, selected);
        foreach (var file in comparisons)
        {
            if (file.Status == BoilerplateCatalog.FileStatus.Different)
            {
                Log.Information("{Path}: differs from the packaged file\n{Diff}", file.Path, file.Diff);
            }
            else
            {
                Log.Information("{Path}: {Status}", file.Path, file.Status == BoilerplateCatalog.FileStatus.Missing ? "missing" : "identical");
            }
        }
        return comparisons.Count(file => file.Status != BoilerplateCatalog.FileStatus.Identical);
    }

    /// <summary>
    /// Adopts the newest packaged boilerplate in an existing solution: rewrites the content between the
    /// <c>anarchy-toolkit</c> markers of managed files and creates packaged files the solution lacks; see
    /// <see cref="BoilerplateSync"/>. Files that differ without markers are reported and left as is.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="paths">Comma-separated packaged paths or folders; <see langword="null"/> for every file but the agent skills.</param>
    /// <param name="dryRun">Whether to only log the planned changes and their diffs.</param>
    /// <returns>The number of files written, or that would be written in a dry run.</returns>
    public static int Sync(string root, string? paths, bool dryRun)
    {
        var selected = paths?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var plan = BoilerplateSync.Plan(root, selected);
        foreach (var change in plan)
        {
            switch (change.Kind)
            {
                case BoilerplateSync.ChangeKind.Preserved:
                    Log.Information("{Path}: {Reason}; not synchronized", change.Path, change.Note ?? "preserved by boilerplate.preserve");
                    break;
                case BoilerplateSync.ChangeKind.Skip:
                    Log.Warning("{Path}: differs but has no anarchy-toolkit markers; left as is (see DiffBoilerplate)", change.Path);
                    break;
                case BoilerplateSync.ChangeKind.UpdateBlock when dryRun:
                    Log.Information("{Path}: the managed block would be synchronized\n{Diff}", change.Path, change.Diff);
                    break;
                case BoilerplateSync.ChangeKind.Create when dryRun:
                    Log.Information("{Path}: would be created", change.Path);
                    break;
            }
        }

        var writable = plan.Where(change => change.IsWritable).ToArray();
        if (!dryRun)
        {
            BoilerplateSync.Apply(root, writable, message => Log.Information("{Message}", message));
        }

        if (writable.Length == 0)
        {
            Log.Information("The boilerplate is up to date.");
        }

        return writable.Length;
    }

    /// <summary>
    /// Regenerates the project map of the root <c>README.md</c> and logs the outcome; see
    /// <see cref="SolutionGuideFiles.SyncReadmeMap"/>.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="dryRun">Whether to only log what would change.</param>
    /// <returns>What the refresh found.</returns>
    public static SolutionGuideFiles.ReadmeMapStatus SyncReadmeMap(string root, bool dryRun)
    {
        var result = SolutionGuideFiles.SyncReadmeMap(root, dryRun);
        switch (result.Status)
        {
            case SolutionGuideFiles.ReadmeMapStatus.Updated when dryRun:
                Log.Information("{Path}: the project map would be updated\n{Diff}", SolutionGuideFiles.ReadmeFile, result.Diff);
                break;
            case SolutionGuideFiles.ReadmeMapStatus.Updated:
                Log.Information("{Path}: updated the project map", SolutionGuideFiles.ReadmeFile);
                break;
            case SolutionGuideFiles.ReadmeMapStatus.Unchanged:
                Log.Information("{Path}: the project map is unchanged", SolutionGuideFiles.ReadmeFile);
                break;
            case SolutionGuideFiles.ReadmeMapStatus.NoReadme:
                Log.Warning("{Path}: not found at the solution root; no project map to update", SolutionGuideFiles.ReadmeFile);
                break;
            case SolutionGuideFiles.ReadmeMapStatus.NoMarkers:
                Log.Warning("{Path}: left untouched; the project map is generated only between the '{Begin}' and '{End}' markers",
                    SolutionGuideFiles.ReadmeFile, "<!-- >>> anarchy-toolkit readmes", "<!-- <<< anarchy-toolkit readmes");
                break;
        }

        return result.Status;
    }
}
