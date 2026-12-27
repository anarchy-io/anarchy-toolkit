using Anarchy.Toolkit.Automation.Build.Cli.Command;
using Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;
using Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;
using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Service.Preset;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Builds;
using Anarchy.Toolkit.Automation.Helpers.Files;
using Anarchy.Toolkit.Automation.Helpers.Solutions;
using Anarchy.Toolkit.Runtime.Cli.Command;
using Spectre.Console;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service;

/// <summary>
/// Runs the tool: parses the command line (showing the help without a command), runs a wizard when needed, and
/// bootstraps, scaffolds, edits preferences or installs the agent skills. Bootstrapping defaults to the working
/// directory; scaffolding and installing the skills look for a solution from the working directory upwards.
/// </summary>
/// <remarks>
/// This is the entry point of the <c>anarchy-toolkit</c> .NET tool; <c>Program.cs</c> only calls
/// <see cref="CreateDefault"/> and <see cref="Run"/>. Expected failures (invalid names, I/O errors while generating)
/// are reported through the <see cref="IToolPrompter"/> and turned into exit code <c>1</c> rather than thrown.
/// </remarks>
/// <param name="prompter">The console interactions used for output, prompts and wizards.</param>
/// <param name="versions">The toolkit package versions written into generated projects.</param>
/// <param name="workingDirectory">
/// The directory relative to which <c>bootstrap</c> resolves its output directory and from which <c>scaffold</c>
/// searches upwards for a solution.
/// </param>
/// <param name="output">
/// Where <c>boilerplate</c> writes plain, uncoloured output that scripts and agents can read; <see cref="Console.Out"/>
/// when <see langword="null"/>.
/// </param>
/// <example>
/// <code language="csharp">
/// return ToolApplication.CreateDefault().Run(args, interactive: !Console.IsInputRedirected);
/// </code>
/// </example>
public sealed class ToolApplication(IToolPrompter prompter, ToolkitPackageVersions versions, string workingDirectory, TextWriter? output = null)
{
    private const string ReviewSettings = "Review each application's settings (auth service URLs, client IDs) before running it.";
    private const string ToolkitPackagePrefix = "Anarchy.Toolkit.";
    private static readonly JsonDocumentOptions PreferenceJsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        AllowDuplicateProperties = false
    };

    /// <summary>
    /// Creates the application for the real console, the package versions embedded in this assembly and the current
    /// directory.
    /// </summary>
    /// <returns>A new <see cref="ToolApplication"/> using <see cref="SpectreToolPrompter"/> on <see cref="AnsiConsole.Console"/>.</returns>
    public static ToolApplication CreateDefault() => new(
        new SpectreToolPrompter(AnsiConsole.Console),
        ToolkitPackageVersionReader.FromAssembly(typeof(ToolApplication).Assembly),
        Directory.GetCurrentDirectory())
    {
        SelfUpdater = ToolSelfUpdater.CreateDefault(Directory.GetCurrentDirectory())
    };

    /// <summary>
    /// Checks NuGet for a newer version of the tool before each command and offers to update; <see langword="null"/>
    /// (the default outside <see cref="CreateDefault"/>) skips the check.
    /// </summary>
    public ToolSelfUpdater? SelfUpdater { get; init; }

    /// <summary>
    /// Creates the <see cref="DependencyUpgrader"/> <c>upgrade</c> uses for the toolkit packages; the default runs the
    /// <c>dotnet</c> on the <c>PATH</c> against the solution's NuGet sources.
    /// </summary>
    public Func<DependencyUpgrader> DependencyUpgraderFactory { get; init; } = () => DependencyUpgrader.CreateDefault();

    /// <summary>
    /// Runs the command given by <paramref name="args"/>.
    /// </summary>
    /// <param name="args">The command-line arguments, without the executable name.</param>
    /// <param name="interactive">
    /// Whether input can be prompted for; when <c>false</c>, commands that need a wizard fail instead.
    /// </param>
    /// <returns>
    /// The process exit code: <c>0</c> on success or help; <c>1</c> on invalid input, failure or cancellation.
    /// </returns>
    public int Run(IReadOnlyList<string> args, bool interactive)
    {
        var command = ToolCommandLine.Parse(args);
        if (command.Mode == ToolMode.Version)
        {
            (output ?? Console.Out).WriteLine(ToolVersion.Current);
            return CliExitCode.Success;
        }

        if (command.Mode == ToolMode.Boilerplate)
        {
            return Boilerplate(command);
        }

        if (command.Mode != ToolMode.Invalid && !(command.Mode == ToolMode.Config && command.ConfigAction == "show"))
        {
            prompter.ShowBanner();
            if (SelfUpdater?.Run(prompter, args, interactive) is { } rerunExitCode)
            {
                return rerunExitCode;
            }
        }

        if (command.Mode == ToolMode.Help)
        {
            prompter.ShowHelp();
            return CliExitCode.Success;
        }
        if (command.Mode == ToolMode.Invalid)
        {
            prompter.Error(command.Error!);
            return CliExitCode.Failure;
        }
        if (command.IsInteractive && !interactive)
        {
            prompter.Error($"Interactive input is unavailable. Usage: {ToolCommandLine.BootstrapUsage} or {ToolCommandLine.ScaffoldUsage}");
            return CliExitCode.Failure;
        }

        if (command.Mode == ToolMode.Config)
        {
            return Configure(command);
        }

        var root = SolutionWorkspace.FindRoot(workingDirectory);
        return command.Mode switch
        {
            ToolMode.Bootstrap => Bootstrap(command),
            ToolMode.Skills => InstallSkills(command.OutputDirectory is { } outputDirectory
                ? Path.GetFullPath(outputDirectory, workingDirectory)
                : root ?? workingDirectory, command.Presets),
            _ when root is null => Fail("No Anarchy solution (.fallout/parameters.json with a Solution) found here or above; run 'anarchy-toolkit bootstrap' first."),
            ToolMode.Upgrade => Upgrade(root, command, interactive),
            _ => Scaffold(root, command)
        };
    }

    private int Bootstrap(ToolCommand command)
    {
        SolutionPlan? plan;
        var interactiveWizard = command.SolutionName is null;
        if (command.SolutionName is null)
        {
            plan = new BootstrapWizard(prompter).Run();
            if (plan is null)
            {
                return Cancelled();
            }
        }
        else if (NameRules.IsValidSolutionName(command.SolutionName))
        {
            SolutionLayout layout;
            IReadOnlyList<PresetManifest> presets;
            AutomationPreferences presetPreferences;
            var rootDirectory = Path.GetFullPath(command.OutputDirectory ?? workingDirectory, workingDirectory);
            try
            {
                presets = command.Presets.Select(reference => PresetCatalog.Load(reference, workingDirectory)).ToArray();
                presetPreferences = AutomationPreferences.Parse("{}").WithEdits(PresetCatalog.Preferences(presets));
                var overrides = LayoutOverrides(command, command.Application?.Kind ?? ApplicationKind.Api, presetPreferences.ResolveLayout());
                layout = presetPreferences.ResolveLayout(overrides);
            }
            catch (Exception exception) when (exception is InvalidOperationException or JsonException or ArgumentException)
            {
                return Fail(exception.Message);
            }
            plan = new SolutionPlan(command.SolutionName, rootDirectory, layout, command.Application is { } cliApplication ? [cliApplication] : [])
            {
                AgentSkills = command.AgentSkills,
                TestKinds = command.TestProjects ? SolutionPlan.AllTestKinds : [],
                MockServer = command.MockServer,
                SharedAppSettings = !command.IsolatedAppSettings && layout.SupportsSharedAppSettings,
                SavePreferences = command.SavePreferences,
                RootNamespace = command.RootNamespace ?? presetPreferences.Get<string>(SolutionNamespace.RootPreference),
                NamespacePrefix = command.NamespacePrefix ?? presetPreferences.Get<string>(SolutionNamespace.PrefixPreference),
                Presets = presets,
                PresetReferences = command.Presets.Select(reference => PresetReference(reference, workingDirectory, rootDirectory)).ToArray()
            };
        }
        else
        {
            return Fail(NameRules.SolutionNameHelp);
        }

        if (SolutionBootstrapper.Validate(plan) is { } invalid)
        {
            return Fail(invalid);
        }

        if (!TryRun($"Creating {plan.Name}", progress => SolutionBootstrapper.Create(plan, versions, progress)))
        {
            return CliExitCode.Failure;
        }

        try
        {
            if (interactiveWizard && plan.SavePreferences)
            {
                SaveLayoutPreferences(plan.RootDirectory, InteractiveLayoutOverrides(plan.Layout));
            }
            else if (command.SavePreferences && (command.LayoutPreset is not null || command.LayeringOverrides is { Count: > 0 }))
            {
                SaveLayoutPreferences(plan.RootDirectory, command.LayoutPreset is not null
                    ? AutomationPreferences.LayoutOverrides(plan.Layout)
                    : command.LayeringOverrides!);
            }

            SolutionItems.Add(plan.RootDirectory, plan.Name + ".sln", [AutomationPreferences.FileName]);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Fail($"Solution created, but preferences could not be saved: {exception.Message}");
        }

        var layoutPreferencesSaved = interactiveWizard
            ? plan.SavePreferences
            : command.SavePreferences && (command.LayoutPreset is not null || command.LayeringOverrides is { Count: > 0 });
        var steps = new List<string> { $"cd {plan.RootDirectory}", "make compile" };
        if (!layoutPreferencesSaved && !IsDefaultLayout(plan.Layout))
        {
            var (cliArguments, anarchyArguments) = LayeringSuggestions(plan.Layout);
            steps.Add(MakeAnarchyTarget(anarchyArguments));
            var suggestedApiName = plan.Layout.SingleApplicationName(ApplicationKind.Api) ?? "NewApi";
            steps.Add($"anarchy-toolkit scaffold api {suggestedApiName} {cliArguments}");
        }
        else
        {
            steps.Add("make check_layering");
        }

        steps.AddRange(plan.Applications.Where(app => app.IsWebHost).Select(app => $"dotnet run --project {plan.Layout.ProjectPath(app)}"));
        steps.AddRange(plan.Applications.Where(app => app.Kind == ApplicationKind.Cli).Select(app => $"dotnet run --project {plan.Layout.ProjectPath(app)} -- --help"));
        steps.Add("anarchy-toolkit scaffold    # add more APIs, jobs, UIs or CLIs later");
        prompter.ShowNextSteps($"{plan.Name} is ready", steps, plan.Applications.Count > 0 ? ReviewSettings : null);
        return CliExitCode.Success;
    }

    private int Boilerplate(ToolCommand command)
    {
        var writer = output ?? Console.Out;
        try
        {
            switch (command.BoilerplateAction)
            {
                case "list":
                    foreach (var path in BoilerplateCatalog.List())
                    {
                        writer.WriteLine(path);
                    }

                    return CliExitCode.Success;
                case "show":
                    if (BoilerplateCatalog.Read(command.Paths[0]) is not { } text)
                    {
                        return Fail($"No packaged boilerplate file '{command.Paths[0]}'; 'anarchy-toolkit boilerplate list' lists them.");
                    }

                    writer.Write(text);
                    return CliExitCode.Success;
                default:
                    var root = SolutionWorkspace.FindRoot(workingDirectory) ?? workingDirectory;
                    var comparisons = BoilerplateCatalog.Compare(root, command.Paths);
                    foreach (var file in comparisons)
                    {
                        if (file.Status == BoilerplateCatalog.FileStatus.Different)
                        {
                            writer.Write(file.Diff);
                        }
                        else
                        {
                            writer.WriteLine($"{(file.Status == BoilerplateCatalog.FileStatus.Missing ? "missing" : "identical")}: {file.Path}");
                        }
                    }
                    return comparisons.Any(file => file.Status != BoilerplateCatalog.FileStatus.Identical) ? CliExitCode.Failure : CliExitCode.Success;
            }
        }
        catch (ArgumentException exception)
        {
            return Fail(exception.Message);
        }
    }

    private int InstallSkills(string root, IReadOnlyList<string> presetReferences)
    {
        if (!Directory.Exists(root))
        {
            return Fail($"{root} does not exist.");
        }

        string[] directories;
        try
        {
            directories = AutomationPreferences.Read(root).Get<string[]>("agentSkills.directories")
                          ?? [AgentSkillTasks.DefaultDirectory];
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return Fail(exception.Message);
        }
        if (!TryRun("Installing the agent skills", progress => {
            SolutionScaffolder.Create(root, null, new ScaffoldOptions { Items = "skills", SkillDirectories = directories, Log = progress });
            var presets = presetReferences.Select(reference => PresetCatalog.Load(reference, workingDirectory)).ToArray();
            if (presets.Length > 0 && directories.Length > 0)
            {
                PresetCatalog.InstallSkills(Path.Combine(root, directories[0]), presets, progress);
            }

            SolutionGuideFiles.WriteIfMissing(root, null, directories.FirstOrDefault() ?? AgentSkillTasks.DefaultDirectory, progress);
        }))
        {
            return CliExitCode.Failure;
        }

        var destination = directories.FirstOrDefault() ?? "(no destination configured)";
        var customDirectories = !directories.SequenceEqual([AgentSkillTasks.DefaultDirectory], StringComparer.Ordinal);
        var skillArguments = customDirectories
            ? $" --AgentSkillsDirectories {string.Join(' ', directories.Select(ShellQuote))}"
            : string.Empty;
        var note = customDirectories
            ? "Skill directories are ordered; the first is the creation destination. The suggested Anarchy targets pass the full ordered list explicitly."
            : null;
        var validateSkills = MakeAnarchyTarget($"ValidateAgentSkills{skillArguments}");
        var syncSkills = MakeAnarchyTarget($"SyncAgentSkills{skillArguments}");
        prompter.ShowNextSteps($"Agent skills installed in {Path.Combine(root, destination)}", [
            $"Commit {destination} so every agent working on the solution can use the skills",
            $"{validateSkills}    # check that the skills list the current make targets",
            $"{syncSkills}        # refresh commands and create skills for #@-marked targets"
        ], note);
        return CliExitCode.Success;
    }

    private int Scaffold(string root, ToolCommand command)
    {
        SolutionWorkspace workspace;
        AutomationPreferences preferences;
        try
        {
            preferences = AutomationPreferences.Read(root);
            var layoutKind = command.Application?.Kind ?? ApplicationKind.Api;
            if (command.RootNamespace is { } rootNamespace && !NameRules.IsValidNamespace(rootNamespace))
            {
                return Fail("--root-namespace must be a dotted C# namespace, such as Acme.Orders.");
            }

            if (command.NamespacePrefix is { } prefix && !NameRules.IsValidNamespace(prefix))
            {
                return Fail("--namespace-prefix must be a dotted C# namespace, such as Acme.");
            }

            workspace = SolutionWorkspace.Load(root, LayoutOverrides(command, layoutKind, preferences.ResolveLayout()), command.RootNamespace, command.NamespacePrefix);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException
                                              or JsonException)
        {
            return Fail(exception.Message);
        }

        if (command.ScaffoldTarget == ScaffoldTarget.Library)
        {
            return ScaffoldLibrary(root, workspace, preferences, command);
        }

        if (command.ScaffoldTarget == ScaffoldTarget.Tests)
        {
            return ScaffoldTests(root, workspace, command);
        }

        var defaultSwagger = preferences.Get<bool?>("scaffolding.swagger") ?? true;
        var defaultSwaggerTheme = preferences.Get<bool?>("scaffolding.swaggerTheme") ?? true;
        var wizard = new ScaffoldWizard(prompter);
        var app = command.Application is null
            ? wizard.Run(workspace, defaultSwaggerTheme, defaultSwagger)
            : command.Application with
            {
                Swagger = command.SwaggerOverride ?? defaultSwagger,
                SwaggerTheme = command.SwaggerThemeOverride ?? defaultSwaggerTheme
            };
        if (app is null)
        {
            return Cancelled();
        }

        if (ApplicationScaffolder.Validate(workspace.Layout, app, workspace.ProjectNames) is { } invalid)
        {
            return Fail(invalid);
        }

        if (!TryRun($"Adding {app.Name}", progress => ApplicationScaffolder.Add(workspace, app, versions, progress)))
        {
            return CliExitCode.Failure;
        }

        var layoutPreferencesSaved = false;
        if (command.SavePreferences || wizard.SaveSwaggerPreferences)
        {
            var selected = new JsonObject();
            if (command.SavePreferences && (command.LayoutPreset is not null || command.LayeringOverrides is { Count: > 0 }))
            {
                selected["layering"] = command.LayoutPreset is not null
                    ? AutomationPreferences.LayoutOverrides(workspace.Layout)
                    : command.LayeringOverrides!.DeepClone();
            }

            if (command.SavePreferences && command.RootNamespace is { } savedRoot)
            {
                SetNested(selected, "scaffolding", "rootNamespace", JsonValue.Create(savedRoot));
            }

            if (command.SavePreferences && command.NamespacePrefix is { } savedPrefix)
            {
                SetNested(selected, "scaffolding", "namespacePrefix", JsonValue.Create(savedPrefix));
            }

            if (command.SavePreferences && command.SwaggerOverride is { } explicitSwagger)
            {
                SetNested(selected, "scaffolding", "swagger", JsonValue.Create(explicitSwagger));
            }

            if (command.SavePreferences && command.SwaggerThemeOverride is { } explicitTheme)
            {
                SetNested(selected, "scaffolding", "swaggerTheme", JsonValue.Create(explicitTheme));
            }

            SelectWorkerHealthPreference(selected, app, command.SavePreferences);
            if (wizard.SaveSwaggerPreferences)
            {
                SetNested(selected, "scaffolding", "swagger", JsonValue.Create(app.Swagger));
                if (app.Swagger)
                {
                    SetNested(selected, "scaffolding", "swaggerTheme", JsonValue.Create(app.SwaggerTheme));
                }
            }
            if (selected.Count > 0)
            {
                try { SaveSelectedPreferences(root, selected); }
                catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
                {
                    return Fail($"Application created, but preferences could not be saved: {exception.Message}");
                }
                layoutPreferencesSaved = selected["layering"] is JsonObject;
            }
        }

        var path = workspace.Layout.ProjectPath(app);
        var steps = new List<string> { "make compile" };
        var layoutWasAlreadySaved = LayoutsEqual(preferences.ResolveLayout(), workspace.Layout);
        if (!IsDefaultLayout(workspace.Layout) && !layoutPreferencesSaved && !layoutWasAlreadySaved)
        {
            var (cliArguments, anarchyArguments) = LayeringSuggestions(workspace.Layout);
            steps.Add(MakeAnarchyTarget(anarchyArguments));
            if (!workspace.Layout.IsSingleApplication)
            {
                steps.Add($"anarchy-toolkit scaffold api NewApi {cliArguments}");
            }
        }
        else
        {
            steps.Add("make check_layering");
        }

        if (app.IsWebHost)
        {
            steps.Add($"dotnet run --project {path}");
        }
        else if (app.Kind == ApplicationKind.Cli)
        {
            steps.Add($"dotnet run --project {path} -- --help");
        }

        prompter.ShowNextSteps($"{path} is ready", steps, ReviewSettings);
        return CliExitCode.Success;
    }

    private int ScaffoldLibrary(string root, SolutionWorkspace workspace, AutomationPreferences preferences, ToolCommand command)
    {
        LibraryProjectPlan plan;
        try { plan = LibraryProjectScaffolder.Plan(workspace, command.LibraryName!, command.LibraryLayer!); }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            return Fail(exception.Message);
        }

        if (!TryRun(command.DryRun ? $"Previewing {plan.ProjectName}" : $"Adding {plan.ProjectName}",
                progress => LibraryProjectScaffolder.Add(workspace, plan, command.DryRun, progress)))
        {
            return CliExitCode.Failure;
        }

        if (command.DryRun)
        {
            return CliExitCode.Success;
        }

        if (command.SavePreferences && (command.LayoutPreset is not null || command.LayeringOverrides is { Count: > 0 }))
        {
            try
            {
                SaveLayoutPreferences(root, command.LayoutPreset is not null
                    ? AutomationPreferences.LayoutOverrides(workspace.Layout)
                    : command.LayeringOverrides!);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                return Fail($"Library project created, but preferences could not be saved: {exception.Message}");
            }
        }

        var path = plan.RelativeProjectPath;
        var steps = new List<string> { "make compile" };
        var layoutWasAlreadySaved = LayoutsEqual(preferences.ResolveLayout(), workspace.Layout);
        var layoutPreferencesSaved = command.SavePreferences && (command.LayoutPreset is not null || command.LayeringOverrides is { Count: > 0 });
        if (!IsDefaultLayout(workspace.Layout) && !layoutPreferencesSaved && !layoutWasAlreadySaved)
        {
            var (cliArguments, anarchyArguments) = LayeringSuggestions(workspace.Layout);
            steps.Add(MakeAnarchyTarget(anarchyArguments));
            steps.Add($"anarchy-toolkit scaffold library NewLibrary --layer {ShellQuote(command.LibraryLayer!)} {cliArguments}");
        }
        else
        {
            steps.Add("make check_layering");
        }

        prompter.ShowNextSteps($"{path} is ready", steps, null);
        return CliExitCode.Success;
    }

    private int ScaffoldTests(string root, SolutionWorkspace workspace, ToolCommand command)
    {
        var kind = command.TestKind ?? prompter.SelectOne("Which test kind should be added?", TestProjectScaffolder.Kinds, value => value);
        if (command.TestKind is null && !prompter.Confirm($"Add the {kind} test project?", true))
        {
            return Cancelled();
        }

        TestProjectPlan plan;
        try
        {
            plan = TestProjectScaffolder.Plan(root, kind, BuildEngineParameters.Read(root), AutomationPreferences.Read(root), command.ForProject);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException or JsonException
                                              or TestSuiteProjectNotFoundException or CommonTestProjectNotFoundException
                                              or SourceProjectNotFoundException or InvalidSourceProjectExtensionException)
        {
            return Fail(exception.Message);
        }

        if (!TryRun(command.DryRun ? $"Previewing {plan.Kind} tests" : $"Adding {plan.ProjectName}",
                progress => TestProjectScaffolder.Add(root, workspace.SolutionFile, plan, command.DryRun, versions, progress, workspace)))
        {
            return CliExitCode.Failure;
        }

        if (command.DryRun)
        {
            return CliExitCode.Success;
        }

        if (command.SavePreferences && (command.LayoutPreset is not null || command.LayeringOverrides is { Count: > 0 }))
        {
            try
            {
                SaveLayoutPreferences(root, command.LayoutPreset is not null
                    ? AutomationPreferences.LayoutOverrides(workspace.Layout)
                    : command.LayeringOverrides!);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                return Fail($"Test project created, but preferences could not be saved: {exception.Message}");
            }
        }

        var testTarget = plan.Kind switch
        {
            "Unit" => "test_unit",
            "Integration" => "test_integration",
            _ => "test_end_to_end"
        };
        prompter.ShowNextSteps($"{plan.RelativeProjectPath} is ready", ["make compile", $"make {testTarget}"], null);
        return CliExitCode.Success;
    }

    private int Configure(ToolCommand command)
    {
        var root = command.OutputDirectory is { } outputDirectory
            ? Path.GetFullPath(outputDirectory, workingDirectory)
            : SolutionWorkspace.FindRoot(workingDirectory);
        if (root is null)
        {
            return Fail("No Anarchy solution found here or above. Pass --output <solution-directory> to choose the preferences root.");
        }

        if (!Directory.Exists(root))
        {
            return Fail($"{root} does not exist.");
        }

        try
        {
            var preferences = AutomationPreferences.Read(root);
            switch (command.ConfigAction)
            {
                case "show":
                    (output ?? Console.Out).WriteLine(preferences.Describe());
                    return CliExitCode.Success;
                case "set":
                    preferences.With(command.PreferenceKey!, command.PreferenceValue!).Save(root);
                    prompter.Info($"Saved {command.PreferenceKey} in {Path.Combine(root, AutomationPreferences.FileName)}.");
                    return CliExitCode.Success;
                case "unset":
                    preferences.With(command.PreferenceKey!, null).Save(root);
                    prompter.Info($"Removed {command.PreferenceKey} from saved preferences.");
                    return CliExitCode.Success;
                case "configure":
                    return ConfigureInteractively(root, preferences);
                default:
                    return Fail("Usage: " + ToolCommandLine.ConfigUsage);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException or JsonException)
        {
            return Fail(exception.Message);
        }
    }

    private int ConfigureInteractively(string root, AutomationPreferences current)
    {
        var keys = AutomationPreferences.Keys;
        var selected = prompter.SelectMany("Which saved preferences should be changed?", keys, key => key);
        if (selected.Count == 0)
        {
            prompter.Info("No preferences selected; nothing was written.");
            return CliExitCode.Success;
        }

        var edits = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var key in selected)
        {
            var value = prompter.Ask($"JSON value for {key} (or 'unset')", null, answer => {
                if (answer.Equals("unset", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                try { JsonNode.Parse(answer, documentOptions: PreferenceJsonOptions); return null; }
                catch (JsonException exception) { return exception.Message; }
            });
            edits[key] = value.Equals("unset", StringComparison.OrdinalIgnoreCase) ? null : value;
        }

        var proposed = current.WithEdits(edits);
        prompter.Info("Proposed preferences (saved overrides and effective layout):");
        prompter.Info(proposed.Describe());
        if (!prompter.Confirm("Write these preferences?", false))
        {
            prompter.Info("Cancelled; no preferences were written.");
            return CliExitCode.Success;
        }
        proposed.Save(root);
        prompter.Info($"Saved preferences to {Path.Combine(root, AutomationPreferences.FileName)}.");
        return CliExitCode.Success;
    }

    private int Upgrade(string root, ToolCommand command, bool interactive)
    {
        var apply = !command.DryRun;
        bool Accept(string question) => apply && (command.AssumeYes || (interactive && prompter.Confirm(question, true)));
        var changed = false;
        if (!command.SkipPackages)
        {
            string solution;
            try
            {
                solution = BuildEngineParameters.GetString(BuildEngineParameters.Read(root), "Solution") is { Length: > 0 } name
                    ? Path.Combine(root, name)
                    : throw new InvalidOperationException("No Solution in .fallout/parameters.json.");
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or JsonException)
            {
                return Fail(exception.Message);
            }

            var upgrader = DependencyUpgraderFactory();
            IReadOnlyList<OutdatedPackage> outdated = [];
            if (!TryRun("Looking for newer Anarchy.Toolkit packages", _ => outdated = upgrader.FindOutdatedAsync(solution, new OutdatedPackageQuery
            {
                VersionLock = DependencyVersionLock.None,
                Include = name => name.StartsWith(ToolkitPackagePrefix, StringComparison.OrdinalIgnoreCase)
            }, CancellationToken.None).GetAwaiter().GetResult()))
            {
                return CliExitCode.Failure;
            }

            if (outdated.Count == 0)
            {
                prompter.Info("The Anarchy.Toolkit packages are up to date.");
            }
            else
            {
                foreach (var package in outdated)
                {
                    prompter.Info($"{package.Name}: {package.Current} -> {package.Latest}");
                }

                var selected = !apply ? []
                    : command.AssumeYes ? outdated
                    : interactive ? prompter.SelectMany("Which packages should be upgraded?", outdated, package => $"{package.Name} {package.Current} -> {package.Latest}")
                    : [];
                if (apply && !command.AssumeYes && !interactive)
                {
                    prompter.Info("Pass --yes to upgrade them without prompting.");
                }

                if (selected.Count > 0)
                {
                    if (!TryRun("Upgrading the Anarchy.Toolkit packages", progress => upgrader.Upgrade(solution, selected, progress)))
                    {
                        return CliExitCode.Failure;
                    }

                    changed = true;
                }
            }
        }

        if (!command.SkipBoilerplate)
        {
            IReadOnlyList<BoilerplateSync.Change> plan;
            try { plan = BoilerplateSync.Plan(root); }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                return Fail(exception.Message);
            }

            foreach (var change in plan)
            {
                prompter.Info(change.Kind switch
                {
                    BoilerplateSync.ChangeKind.UpdateBlock => $"Update the anarchy-toolkit block of {change.Path}",
                    BoilerplateSync.ChangeKind.Create => $"Create {change.Path}",
                    BoilerplateSync.ChangeKind.Preserved when change.Note is { } note => $"Leave out {change.Path}: {note}",
                    BoilerplateSync.ChangeKind.Preserved => $"Keep {change.Path}: listed in boilerplate.preserve",
                    _ => $"Leave {change.Path} as is: it differs but has no anarchy-toolkit markers (anarchy-toolkit boilerplate diff {change.Path})"
                });
                if (command.DryRun && change.Kind == BoilerplateSync.ChangeKind.UpdateBlock)
                {
                    (output ?? Console.Out).Write(change.Diff);
                }
            }

            var writable = plan.Where(change => change.IsWritable).ToArray();
            if (writable.Length == 0)
            {
                prompter.Info("The boilerplate is up to date.");
            }
            else if (Accept("Re-synchronize the boilerplate (rewrite the content between the anarchy-toolkit markers)?"))
            {
                if (!TryRun("Re-synchronizing the boilerplate", progress => BoilerplateSync.Apply(root, writable, progress)))
                {
                    return CliExitCode.Failure;
                }

                changed = true;
            }
        }

        if (changed)
        {
            prompter.ShowNextSteps("Anarchy upgraded", ["git diff    # review the changes", "make compile", "make test_unit"],
                "Read the RELEASE-NOTES.md of the upgraded packages for breaking changes.");
        }
        else if (command.DryRun)
        {
            prompter.Info("Dry run: nothing was written.");
        }

        return CliExitCode.Success;
    }

    private static void SaveLayoutPreferences(string root, JsonObject selected)
    {
        AutomationPreferences.Read(root).WithLayering(selected).Save(root);
    }

    internal static void SelectWorkerHealthPreference(JsonObject selected, ApplicationSpec app, bool savePreferences)
    {
        if (savePreferences && app.Kind == ApplicationKind.Job && app.Container)
        {
            SetNested(selected, "workers", "health", JsonValue.Create("inProcess"));
        }
    }

    internal static void SaveSelectedPreferences(string root, JsonObject selected)
    {
        var preferences = AutomationPreferences.Read(root);
        if (selected["layering"] is JsonObject layering)
        {
            preferences = preferences.WithLayering(layering);
        }

        foreach (var section in new[] { "scaffolding", "workers" })
        {
            if (selected[section] is not JsonObject values)
            {
                continue;
            }

            foreach (var (key, value) in values)
            {
                preferences = preferences.With(section + "." + key, value?.ToJsonString());
            }
        }
        preferences.Save(root);
    }

    private static bool IsDefaultLayout(SolutionLayout layout)
    {
        var baseline = AutomationPreferences.Parse("{}").ResolveLayout();
        return LayoutsEqual(layout, baseline);
    }

    private static JsonObject LayoutOverrides(ToolCommand command, ApplicationKind kind, SolutionLayout savedLayout)
    {
        var overrides = command.LayeringOverrides is null
            ? new JsonObject()
            : (JsonObject)command.LayeringOverrides.DeepClone();
        if (command.LayoutPreset is not { } preset)
        {
            return overrides;
        }

        if (NameRules.ReservedApplicationNameHelp(command.ApplicationFolder) is { } reserved)
        {
            throw new InvalidOperationException(reserved);
        }

        var root = overrides["root"]?.GetValue<string>() ?? SolutionLayout.DefaultRoot;
        var folder = command.ApplicationFolder ?? command.Application?.Name ?? savedLayout.SingleApplicationName(kind)
                     ?? SolutionLayoutPresets.SingleAppName(kind, command.Application?.JobMode ?? JobExecutionMode.Worker);
        var mode = overrides["mode"]?.GetValue<string>() switch
        {
            "folder" => LayeringMode.Folder,
            "prefix" => LayeringMode.Prefix,
            _ => savedLayout.Mode
        };
        var presetOverrides = AutomationPreferences.LayoutOverrides(SolutionLayoutPresets.Create(preset, kind, folder, root, mode));
        if (overrides["mode"]?.GetValue<string>() == "prefix")
        {
            presetOverrides.Remove("libraryRoot");
            presetOverrides.Remove("applicationFolders");
        }
        foreach (var (key, value) in overrides)
        {
            presetOverrides[key] = value?.DeepClone();
        }

        return presetOverrides;
    }

    private static JsonObject InteractiveLayoutOverrides(SolutionLayout layout)
    {
        var overrides = new JsonObject
        {
            ["mode"] = layout.Mode == LayeringMode.Folder ? "folder" : "prefix",
            ["layers"] = JsonSerializer.SerializeToNode(layout.Layers)
        };
        if (layout.Root != SolutionLayout.DefaultRoot)
        {
            overrides["root"] = layout.Root;
        }

        if (layout.IsPackages)
        {
            overrides["packages"] = true;
        }

        if (layout.SingleApplication)
        {
            overrides["singleApplication"] = true;
            overrides["applicationName"] = layout.SingleApplicationProjectName;
        }
        if (layout.Mode == LayeringMode.Folder)
        {
            var baseline = new SolutionLayout(LayeringMode.Folder, layout.Layers) { Root = layout.Root };
            if (layout.LibraryRoot != baseline.LibraryRoot)
            {
                overrides["libraryRoot"] = layout.LibraryRoot;
            }

            if (!LayoutsEqual(layout, baseline))
            {
                overrides["applicationFolders"] = JsonSerializer.SerializeToNode(layout.ApplicationFolders);
            }
        }
        return overrides;
    }

    private static bool LayoutsEqual(SolutionLayout left, SolutionLayout right) =>
        left.Mode == right.Mode && left.IsPackages == right.IsPackages && left.SingleApplication == right.SingleApplication &&
        string.Equals(left.SingleApplicationProjectName, right.SingleApplicationProjectName, StringComparison.Ordinal) &&
        left.Layers.SequenceEqual(right.Layers, StringComparer.Ordinal) &&
        string.Equals(left.Root, right.Root, StringComparison.Ordinal) &&
        string.Equals(left.LibraryRoot, right.LibraryRoot, StringComparison.Ordinal) &&
        left.ApplicationFolders.Count == right.ApplicationFolders.Count &&
        left.ApplicationFolders.OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .SequenceEqual(right.ApplicationFolders.OrderBy(entry => entry.Key, StringComparer.Ordinal));

    private static (string CliArguments, string AnarchyArguments) LayeringSuggestions(SolutionLayout layout)
    {
        var mode = layout.Mode == LayeringMode.Folder ? "folder" : "prefix";
        var layers = JsonSerializer.Serialize(layout.Layers);
        var cli = $"--layering {mode} --layering-layers {ShellQuote(layers)} --layering-root {ShellQuote(layout.Root)}";
        var anarchy = $"CheckLayering --LayeringMode {ShellQuote(mode)} --LayeringLayers {string.Join(' ', layout.Layers.Select(ShellQuote))} --LayeringRoot {ShellQuote(layout.Root)}";
        if (layout.Mode == LayeringMode.Folder)
        {
            var mappings = layout.ApplicationFolders.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
            var applicationFolders = JsonSerializer.Serialize(mappings);
            cli += $" --layering-library-root {ShellQuote(layout.LibraryRoot!)} --layering-application-folders {ShellQuote(applicationFolders)}";
            anarchy += $" --LayeringLibraryRoot {ShellQuote(layout.LibraryRoot!)} --LayeringApplicationFolders {ShellQuote(applicationFolders)}";
        }
        else if (layout.SingleApplication)
        {
            cli = $"--layout single-app --application-folder {ShellQuote(layout.SingleApplicationProjectName!)} {cli}";
        }
        return (cli, anarchy);
    }

    private static string MakeAnarchyTarget(string arguments) => $"make anarchy TARGET={ShellQuote(arguments)}";

    private static string ShellQuote(string value) => "'" + value.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'";

    private static void SetNested(JsonObject target, string section, string property, JsonNode? value)
    {
        if (target[section] is not JsonObject nested)
        {
            target[section] = nested = new JsonObject();
        }

        nested[property] = value;
    }

    private bool TryRun(string title, Action<Action<string>> action)
    {
        try
        {
            prompter.RunWithProgress(title, action);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
                                              or InvalidOperationException or InvalidTestProjectFileException or System.ComponentModel.Win32Exception)
        {
            prompter.Error($"Failed: {exception.Message}");
            prompter.Error("If generation started, inspect the output before retrying.");
            return false;
        }
    }

    private int Cancelled()
    {
        prompter.Info("Cancelled; no files were created.");
        return CliExitCode.Failure;
    }

    private int Fail(string message)
    {
        prompter.Error(message);
        return CliExitCode.Failure;
    }

    // A preset folder is saved relative to the new solution, so the solution stays movable; a package id as given.
    private static string PresetReference(string reference, string workingDirectory, string solutionRoot)
    {
        var path = Path.GetFullPath(reference, workingDirectory);
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            return reference;
        }

        return Path.GetRelativePath(PhysicalPath.Resolve(solutionRoot), PhysicalPath.Resolve(path)).Replace('\\', '/');
    }
}
