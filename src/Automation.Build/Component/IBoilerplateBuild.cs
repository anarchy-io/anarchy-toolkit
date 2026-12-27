using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using Anarchy.Toolkit.Automation.Core.Service;
using Fallout.Common;

namespace Anarchy.Toolkit.Automation.Build.Component;

/// <summary>
/// Creates a starter solution without requiring an existing solution.
/// </summary>
/// <remarks>
/// It can be composed on <see cref="AnarchyBuild"/> before any solution exists.
/// </remarks>
public interface IBoilerplateBuild : IAutomationPreferencesBuild
{
    /// <summary>
    /// The name of the solution to create (<c>--boilerplate-solution-name</c>); <see langword="null"/> lets the
    /// scaffolder choose its default.
    /// </summary>
    [Parameter("Name of the solution to create")]
    string? BoilerplateSolutionName => TryGetValue(() => BoilerplateSolutionName);

    /// <summary>
    /// Comma-separated boilerplate items or script paths to include (<c>--boilerplate-items</c>); all when not set.
    /// See <see cref="Tasks.BoilerplateOptions.Items"/>.
    /// </summary>
    [Parameter("Comma-separated boilerplate items to include (default: all but the agent skills, which 'skills' selects)")]
    string? BoilerplateItems => TryGetValue(() => BoilerplateItems) ?? Preference<string>("boilerplate.items");

    /// <summary>
    /// Comma-separated boilerplate items or script paths to exclude (<c>--boilerplate-exclude</c>).
    /// See <see cref="Tasks.BoilerplateOptions.Exclude"/>.
    /// </summary>
    [Parameter("Comma-separated boilerplate items to exclude")]
    string? BoilerplateExclude => TryGetValue(() => BoilerplateExclude) ?? Preference<string>("boilerplate.exclude");

    /// <summary>
    /// Whether to sync the packaged settings into the managed block of existing <c>.gitignore</c> and
    /// <c>.editorconfig</c> files, and add the packaged test runner to <c>global.json</c> (<c>--append-existing</c>),
    /// instead of leaving them untouched. Defaults to <see langword="false"/>.
    /// See <see cref="Tasks.BoilerplateOptions.AppendExisting"/>.
    /// </summary>
    [Parameter("Sync the packaged .gitignore and .editorconfig into a managed block of existing files, and add the packaged test runner to global.json")]
    bool AppendExisting => TryGetValue<bool?>(() => AppendExisting) ?? false;

    /// <summary>
    /// Misspelled alias of <see cref="AppendExisting"/>, accepted as <c>--apend-existing</c>.
    /// </summary>
    [Parameter("Alias for --append-existing", Name = "apend-existing")]
    bool ApendExisting => TryGetValue<bool?>(() => ApendExisting) ?? false;

    /// <summary>
    /// Whether <see cref="SetupBoilerplate"/>, <see cref="SyncBoilerplate"/> and <see cref="SyncReadmeMap"/> only report
    /// what they would do (<c>--boilerplate-dry-run</c>).
    /// Defaults to <see langword="false"/>.
    /// </summary>
    [Parameter("Only report what SetupBoilerplate, SyncBoilerplate or SyncReadmeMap would change, without writing")]
    bool BoilerplateDryRun => TryGetValue<bool?>(() => BoilerplateDryRun) ?? false;

    /// <summary>
    /// Creates the starter solution, scripts and Makefile in <see cref="FalloutBuild.RootDirectory"/>
    /// through <see cref="Tasks.BoilerplateTasks.Create(string, string?, Tasks.BoilerplateOptions)"/>, then
    /// <c>build/README.md</c> (see <see cref="BuildHostScaffolder.CreateReadme"/>). When the agent skills are selected,
    /// it also adds the root <c>AGENTS.md</c> and <c>README.md</c> when absent (see
    /// <see cref="SolutionGuideFiles.WriteIfMissing"/>). Existing files are not replaced.
    /// </summary>
    Target SetupBoilerplate => d => d
        .Description("Creates an Anarchy-style starter solution, scripts and Makefile")
        .Executes(() => {
            BoilerplateTasks.Create(RootDirectory, BoilerplateSolutionName, new BoilerplateOptions
            {
                Items = BoilerplateItems,
                Exclude = BoilerplateExclude,
                AppendExisting = AppendExisting || ApendExisting,
                SkillDirectories = AgentSkillsDirectories,
                DryRun = BoilerplateDryRun
            });
            if (BoilerplateDryRun)
            {
                return;
            }

            BuildHostScaffolder.CreateReadme(RootDirectory);
            if (SelectsSkills(BoilerplateItems))
            {
                SolutionGuideFiles.WriteIfMissing(RootDirectory, BoilerplateSolutionName,
                    AgentSkillsDirectories.FirstOrDefault() ?? AgentSkillTasks.DefaultDirectory, message => Serilog.Log.Information("{Message}", message));
            }
        });

    /// <summary>Whether boilerplate items select the agent skills (an explicit <c>skills</c> item).</summary>
    /// <param name="items">The comma-separated items; <see langword="null"/> selects all but the skills.</param>
    /// <returns><see langword="true"/> when <c>skills</c> is listed.</returns>
    static bool SelectsSkills(string? items) => items is not null &&
        items.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(item => string.Equals(item, "skills", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Shows how the solution's copies of the packaged boilerplate files (those selected by
    /// <see cref="BoilerplateItems"/>, or all but the agent skills) differ from the packaged ones, without writing.
    /// See <see cref="Tasks.BoilerplateTasks.Diff"/>.
    /// </summary>
    Target DiffBoilerplate => d => d
        .Description("Shows how the solution's boilerplate files differ from the packaged ones")
        .Executes(() => { BoilerplateTasks.Diff(RootDirectory, BoilerplateItems); });

    /// <summary>
    /// Adopts the newest packaged boilerplate after the initial bootstrap: rewrites the content between the
    /// <c>anarchy-toolkit</c> markers of the managed files (Makefile, make targets, top-level scripts, settings files,
    /// <c>nuget.config</c>) and creates packaged files the solution is missing, limited to <see cref="BoilerplateItems"/>
    /// when set (packaged paths or folders). Content outside the markers is kept; files that differ without markers are
    /// reported and left as is. With <see cref="BoilerplateDryRun"/>, only the planned changes and their diffs are shown.
    /// See <see cref="Tasks.BoilerplateTasks.Sync"/>.
    /// </summary>
    Target SyncBoilerplate => d => d
        .Description("Adopts the newest packaged boilerplate: syncs the anarchy-toolkit blocks and adds missing files")
        .Executes(() => { BoilerplateTasks.Sync(RootDirectory, BoilerplateItems, BoilerplateDryRun); });

    /// <summary>
    /// Regenerates the list of project READMEs in the root <c>README.md</c>, for projects added by hand rather than
    /// scaffolded. Only the content between the <c>anarchy-toolkit readmes</c> markers is rewritten; a README without
    /// them is left untouched. With <see cref="BoilerplateDryRun"/>, only the outcome and its diff are shown.
    /// See <see cref="Tasks.BoilerplateTasks.SyncReadmeMap"/>.
    /// </summary>
    Target SyncReadmeMap => d => d
        .Description("Regenerates the project map between the markers of the root README.md")
        .Executes(() => { BoilerplateTasks.SyncReadmeMap(RootDirectory, BoilerplateDryRun); });
}
