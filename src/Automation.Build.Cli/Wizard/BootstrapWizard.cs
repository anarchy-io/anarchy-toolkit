using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Validation;

namespace Anarchy.Toolkit.Automation.Build.Cli.Wizard;

/// <summary>
/// Guides the user through naming the solution, choosing its directory and layering, adding APIs, jobs, UIs and CLIs, the
/// settings (shared by default in a monorepo), the test projects (all of them by default), an optional mock server host,
/// and optionally installing the agent skills.
/// </summary>
/// <remarks>
/// <see cref="Service.ToolApplication"/> runs it for <c>anarchy-toolkit bootstrap</c> when no solution name is given. Answers
/// are validated as they are entered, so the returned plan has already passed name, directory and layer checks.
/// </remarks>
/// <param name="prompter">The console interactions to run the wizard through.</param>
public sealed class BootstrapWizard(IToolPrompter prompter)
{
    /// <summary>
    /// Asks for the solution's settings, shows the resulting plan and asks for confirmation.
    /// </summary>
    /// <returns>The confirmed plan, or <c>null</c> if the user declined it.</returns>
    public SolutionPlan? Run()
    {
        prompter.ShowWelcome("Anarchy solution bootstrap",
            "Creates a solution with Anarchy automation (powered by Fallout Build), layered libraries and the APIs, jobs, UIs and CLIs you choose.");

        prompter.ShowSection("1 / 5 · Solution", "Name the solution and choose where it will be created.");
        var name = prompter.Ask("Solution name", null,
            answer => NameRules.IsValidSolutionName(answer) ? null : NameRules.SolutionNameHelp);
        var directory = prompter.Ask("Output directory", name, SolutionBootstrapper.ValidateRootDirectory);
        var kindOfSolution = prompter.SelectOne("What will the solution contain?",
            [SolutionLayoutPreset.SingleApp, SolutionLayoutPreset.Monorepo, SolutionLayoutPreset.Packages], preset => preset switch {
                SolutionLayoutPreset.SingleApp => "One application (single-app layout)",
                SolutionLayoutPreset.Monorepo => "Several applications (monorepo layout)",
                _ => "Packages (package monorepo, like the toolkit itself)"
            });
        var prefix = prompter.Ask($"Organization namespace prefix (optional, e.g. Acme for Acme.{name})", "", answer =>
            string.IsNullOrWhiteSpace(answer) || SolutionNamespace.IsValid(answer) ? null : "Use a dotted C# namespace, such as Acme.");
        var namespacePrefix = string.IsNullOrWhiteSpace(prefix) ? null : prefix.Trim();
        prompter.ShowSection("2 / 5 · Layout", "Choose how projects are organized and layers are checked.");
        if (kindOfSolution == SolutionLayoutPreset.Packages)
        {
            return RunPackages(name, directory, namespacePrefix);
        }

        var singleApplication = kindOfSolution == SolutionLayoutPreset.SingleApp;
        ApplicationKind? singleKind = singleApplication
            ? prompter.SelectOne("What kind of application?", SolutionLayout.Kinds, Labels.DescribeKind)
            : null;
        var applicationFolder = singleApplication
            ? prompter.Ask("Application project name (also its folder: src/<name>/<name>.csproj)", SolutionLayoutPresets.SingleAppName(singleKind!.Value), ValidateApplicationFolder)
            : null;
        var layout = AskLayout(singleApplication, singleKind, applicationFolder);

        prompter.ShowSection("3 / 5 · Applications", "Configure each application separately.");
        var applications = new List<ApplicationSpec>();
        if (singleKind is { } kind)
        {
            AskApplications(layout, kind, applications, allowMore: false, fixedName: applicationFolder);
        }
        else
        {
            var kinds = SolutionLayout.Kinds.Where(layout.Supports).ToArray();
            var selected = prompter.SelectMany("Which applications should the solution start with?", kinds, Labels.DescribeKind);
            foreach (var selectedKind in kinds.Where(selected.Contains))
            {
                AskApplications(layout, selectedKind, applications);
            }
        }

        prompter.ShowSection("4 / 5 · Settings and tooling", "Choose settings, tests and optional tools for the solution.");
        var sharedSettings = layout.SupportsSharedAppSettings && prompter.SelectOne(
            "How should the applications get their settings?", [true, false], shared => shared
                ? "Shared (default) - one set of settings for all applications"
                : "Isolated - each application has its own settings");
        var tests = prompter.Confirm($"Create the {string.Join(", ", SolutionPlan.AllTestKinds)} test projects?", true);
        var mockServer = prompter.Confirm($"Create a mock server host (tests/{Core.Template.TestTemplates.MockServerProject})?", false);
        var skills = prompter.Confirm("Install the toolkit's agent skills (.agents/skills) for AI coding agents?", false);

        var plan = new SolutionPlan(name, Path.GetFullPath(directory), layout, applications)
        {
            AgentSkills = skills,
            TestKinds = tests ? SolutionPlan.AllTestKinds : [],
            MockServer = mockServer,
            SharedAppSettings = sharedSettings,
            NamespacePrefix = namespacePrefix
        };
        prompter.ShowSection("5 / 5 · Review", "Review the plan before creating any files.");
        prompter.ShowPlan(plan);
        var savePreferences = prompter.Confirm(namespacePrefix is null
            ? "Save the selected layering preferences in .anarchy-toolkit.json?"
            : "Save the selected layering preferences and the namespace prefix in .anarchy-toolkit.json?", false);
        plan = plan with { SavePreferences = savePreferences };

        return prompter.Confirm("Create the solution?", true) ? plan : null;
    }

    // A package monorepo: prefix layering (one package per project, named after its package ID), an optional
    // organization prefix for the namespaces and package IDs, and no applications or shared settings.
    private SolutionPlan? RunPackages(string name, string directory, string? prefix)
    {
        var preset = SolutionLayoutPresets.Create(SolutionLayoutPreset.Packages);
        var layers = prompter.Ask("Layers, innermost first", string.Join(", ", preset.Layers), answer => {
            var parsed = ParseLayers(answer);
            if (NameRules.ValidateLayers(parsed) is { } invalid)
            {
                return invalid;
            }

            return parsed.Contains(SolutionLayout.AppsLayer, StringComparer.Ordinal)
                ? $"A package monorepo has no {SolutionLayout.AppsLayer} layer."
                : null;
        });
        var layout = preset with { Layers = ParseLayers(layers) };

        prompter.ShowSection("3 / 5 · Applications", "A package monorepo has no applications: each layer starts with one package.");
        prompter.ShowSection("4 / 5 · Settings and tooling", "Choose tests and optional tools for the solution.");
        var tests = prompter.Confirm($"Create the {string.Join(", ", SolutionPlan.AllTestKinds)} test projects?", true);
        var skills = prompter.Confirm("Install the toolkit's agent skills (.agents/skills) for AI coding agents?", false);

        var plan = new SolutionPlan(name, Path.GetFullPath(directory), layout, [])
        {
            AgentSkills = skills,
            TestKinds = tests ? SolutionPlan.AllTestKinds : [],
            NamespacePrefix = prefix
        };
        prompter.ShowSection("5 / 5 · Review", "Review the plan before creating any files.");
        prompter.ShowPlan(plan);
        var savePreferences = prompter.Confirm("Save the selected layering preferences in .anarchy-toolkit.json? (recommended: later commands then find the packages)", true);
        plan = plan with { SavePreferences = savePreferences };

        return prompter.Confirm("Create the solution?", true) ? plan : null;
    }

    private SolutionLayout AskLayout(bool singleApplication, ApplicationKind? kind, string? applicationFolder)
    {
        var mode = prompter.SelectOne("How should the layering check find each project's layer?",
            [LayeringMode.Folder, LayeringMode.Prefix], Labels.DescribeMode);
        var preset = singleApplication
            ? SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, kind!.Value, applicationFolder!)
            : SolutionLayoutPresets.Create(SolutionLayoutPreset.Monorepo);
        var layers = prompter.Ask("Layers, innermost first", string.Join(", ", preset.Layers), answer => {
            var parsed = ParseLayers(answer);
            if (NameRules.ValidateLayers(parsed) is { } invalid)
            {
                return invalid;
            }

            return singleApplication && (parsed.Length < 3 || !parsed[..^1].Contains(SolutionLayout.InfrastructureLayer, StringComparer.Ordinal) ||
                                         !parsed[..^1].Contains(SolutionLayout.BootstrapLayer, StringComparer.Ordinal))
                ? $"The {Labels.Of(kind!.Value)} application is the only project of the last layer; the layers before it need {SolutionLayout.InfrastructureLayer} and {SolutionLayout.BootstrapLayer}, which hold its settings."
                : null;
        });

        var selectedLayers = ParseLayers(layers);
        if (mode == LayeringMode.Prefix)
        {
            return singleApplication
                ? SolutionLayoutPresets.SingleAppPrefix(selectedLayers, applicationFolder!, preset.Root)
                : new SolutionLayout(mode, selectedLayers) { Root = preset.Root };
        }

        return preset with
        {
            Mode = mode,
            Layers = selectedLayers,
            ApplicationFolders = singleApplication
                ? SolutionLayoutPresets.SingleApp(selectedLayers, applicationFolder!, preset.Root).ApplicationFolders
                : SolutionLayout.Kinds.Where(applicationKind => selectedLayers.Contains(SolutionLayout.LayerOf(applicationKind)))
                    .ToDictionary(applicationKind => $"{preset.Root}/{SolutionLayout.AppsLayer}/{SolutionLayout.FolderOf(applicationKind)}", SolutionLayout.LayerOf)
        };
    }

    private static string? ValidateApplicationFolder(string answer)
    {
        if (!NameRules.IsValidApplicationName(answer))
        {
            return $"'{answer}': {NameRules.ApplicationNameHelp}";
        }

        if (NameRules.ReservedApplicationNameHelp(answer) is { } reserved)
        {
            return reserved;
        }

        return SolutionLayout.DefaultLayers.Contains(answer, StringComparer.OrdinalIgnoreCase)
            ? $"'{answer}' already names a layer."
            : null;
    }

    private static string[] ParseLayers(string answer) =>
        answer.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void AskApplications(SolutionLayout layout, ApplicationKind kind, List<ApplicationSpec> applications, bool allowMore = true,
        string? fixedName = null)
    {
        var number = 1;
        do
        {
            var taken = layout.Layers.Concat(applications.Select(layout.ProjectName)).ToArray();
            var appName = fixedName ?? prompter.Ask($"Name of {Labels.Of(kind)} #{number}", null,
                answer => ApplicationScaffolder.Validate(layout, new ApplicationSpec(kind, answer), taken));
            prompter.ShowSection($"{Labels.Of(kind)} #{number}: {appName}", "Choose the options for this application.");
            var swagger = kind != ApplicationKind.Api || prompter.Confirm("Include Swagger?", true);
            var swaggerTheme = kind != ApplicationKind.Api || !swagger || prompter.Confirm("Use the toolkit's Swagger UI theme?", true);
            applications.Add(EntryPointWizard.Ask(prompter, new ApplicationSpec(kind, appName, swaggerTheme) { Swagger = swagger }));
            number++;
        } while (allowMore && prompter.Confirm($"Add another {Labels.Of(kind)}?", false));
    }
}
