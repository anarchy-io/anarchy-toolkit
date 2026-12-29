using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Helpers.Banners;
using Anarchy.Toolkit.Core.Helpers.Ports;
using Anarchy.Toolkit.Runtime.Cli.Command;
using Anarchy.Toolkit.Runtime.Cli.Wizard;
using Spectre.Console;

namespace Anarchy.Toolkit.Automation.Build.Cli.Wizard;

/// <summary>
/// An <see cref="IToolPrompter"/> on Spectre.Console: the generic <see cref="SpectreWizardPrompter"/> plus the banner,
/// the tool's usage and tables previewing the projects to create. The banner is skipped when output is redirected.
/// </summary>
/// <remarks>
/// This is the prompter used by <see cref="Service.ToolApplication.CreateDefault"/>. Tests typically substitute their own
/// <see cref="IToolPrompter"/> instead, or pass a Spectre.Console test console to this class.
/// </remarks>
/// <param name="console">The Spectre.Console console all prompts and output go to.</param>
/// <example>
/// <code language="csharp">
/// var prompter = new SpectreToolPrompter(Spectre.Console.AnsiConsole.Console);
/// var plan = new BootstrapWizard(prompter).Run();
/// </code>
/// </example>
public sealed class SpectreToolPrompter(IAnsiConsole console) : SpectreWizardPrompter(console), IToolPrompter
{
    private static readonly CliUsage Usage = new(
        $"Anarchy toolkit commands (v{ToolVersion.Current})",
        [
            new("anarchy-toolkit bootstrap", "Guided setup of a new solution."),
            new("anarchy-toolkit bootstrap <name> [--output <dir>] [--cli <Name>] [--with-skills] [--no-tests] [--with-mock-server] [--isolated-app-settings] [layout options] [--save-preferences]", "Create a solution without prompts."),
            new("anarchy-toolkit scaffold", "Guided addition of an API, job, UI, CLI or test project."),
            new("anarchy-toolkit scaffold api|job|ui|cli <Name> [--container] [--lambda-api [--response-streaming] | --lambda-event] [--job-mode worker|once] [--swagger|--no-swagger] [--swagger-theme|--no-swagger-theme] [layout options] [--save-preferences]", "Add an application without prompts; options apply to supported kinds."),
            new("anarchy-toolkit scaffold library <Name> --layer <Layer> [layout options] [--dry-run] [--save-preferences]", "Add a library in a configured layer."),
            new("anarchy-toolkit scaffold tests [unit|integration|endtoend] [--for <src-project.csproj>] [layout options] [--dry-run] [--save-preferences]", "Add a test project or extend a test suite with a source-project reference."),
            new("anarchy-toolkit config show|set <key> <json-value>|unset <key>|configure [--output <dir>]", "Show or edit optional solution preferences."),
            new("anarchy-toolkit skills install [--output <dir>]", "Install agent skills into the first configured destination."),
            new("anarchy-toolkit boilerplate list", "List packaged boilerplate files."),
            new("anarchy-toolkit boilerplate show <path>", "Print a packaged file."),
            new("anarchy-toolkit boilerplate diff [<path>...]", "Compare solution files with the packaged copies; exit 1 if different."),
            new("anarchy-toolkit upgrade [--yes] [--dry-run] [--skip-packages] [--skip-boilerplate]", "Upgrade the solution's Anarchy.Toolkit packages and re-synchronize the anarchy-toolkit blocks of its boilerplate."),
            new("anarchy-toolkit [--help]", "Show this help."),
            new("anarchy-toolkit --version", "Print the tool's version.")
        ],
        "Existing files are never overwritten, except the anarchy-toolkit blocks rewritten by upgrade. Preferences are saved only when requested. The tool checks NuGet for newer versions of itself (set ANARCHY_TOOLKIT_NO_UPDATE_CHECK=1 to skip). The .NET 10 SDK is required.")
    {
        Sections = [
            new("Layout options", "--layout monorepo|single-app|packages, --application-folder <name>, --layering folder|prefix, --layering-layers <JSON array>, --layering-root <path>, --layering-library-root <path>, --layering-application-folders <JSON object>")
        ]
    };

    /// <inheritdoc/>
    public void ShowBanner() => new ConsoleBannerOptions().Write(Console);

    /// <inheritdoc/>
    public void ShowHelp() => ShowUsage(Usage);

    /// <inheritdoc/>
    public void ShowPlan(SolutionPlan plan)
    {
        Console.WriteLine();
        Console.MarkupLine($"[bold]{Markup.Escape(plan.Name)}[/] in [blue]{Markup.Escape(plan.RootDirectory)}[/]");
        Console.MarkupLine($"[grey]Layering by {(plan.Layout.Mode == LayeringMode.Folder ? "folder" : "name prefix")}: {Markup.Escape(string.Join(" < ", plan.Layout.Layers))}[/]");

        var table = NewProjectTable();
        table.AddRow("build", "build/_build.csproj", "", "", "");
        foreach (var layer in plan.Layout.LibraryLayers)
        {
            table.AddRow(plan.Layout.IsPackages ? "package" : "library", Markup.Escape(plan.Layout.LibraryProjectPath(layer)), Markup.Escape(layer), "", "");
        }

        var ports = plan.Ports;
        foreach (var app in plan.Applications)
        {
            AddApplicationRow(table, plan.Layout, app, ports.TryGetValue(app, out var port) ? port : null);
        }

        if (plan.TestKinds.Count > 0)
        {
            table.AddRow("tests", Markup.Escape(SolutionPlan.TestProjectPath(plan.CommonTestProject)), "", "", "");
        }

        foreach (var kind in plan.TestKinds)
        {
            table.AddRow("tests", Markup.Escape(SolutionPlan.TestProjectPath(kind)), "", "", "");
        }

        if (plan.MockServer)
        {
            table.AddRow("mock server", Markup.Escape(SolutionPlan.TestProjectPath(Core.Template.TestTemplates.MockServerProject)), "", "", "");
        }

        Console.Write(table);
        if (plan.SharedAppSettings)
        {
            Console.MarkupLine("[grey]With one AppSettings shared by every application[/]");
        }

        if (plan.AgentSkills)
        {
            Console.MarkupLine("[grey]With the toolkit's agent skills in .agents/skills[/]");
        }
    }

    /// <inheritdoc/>
    public void ShowScaffold(SolutionWorkspace workspace, ApplicationSpec app)
    {
        Console.WriteLine();
        var table = NewProjectTable();
        var ports = LocalPorts.Assign(app.IsWebHost ? [app] : Array.Empty<ApplicationSpec>(), workspace.UsedPorts);
        AddApplicationRow(table, workspace.Layout, app, ports.TryGetValue(app, out var port) ? port : null);
        Console.Write(table);
    }

    private static Table NewProjectTable() => new Table().Border(TableBorder.Rounded).BorderColor(Color.Grey)
        .AddColumns("[bold cyan]Kind[/]", "[bold cyan]Project[/]", "[bold cyan]Layer[/]", "[bold cyan]Local URLs[/]", "[bold cyan]Entry points[/]");

    private static void AddApplicationRow(Table table, SolutionLayout layout, ApplicationSpec app, (int Http, int Https)? port)
    {
        var mode = app.Kind switch
        {
            ApplicationKind.Job => app.JobMode.ToString(),
            ApplicationKind.Cli => "command line",
            _ => "local"
        };
        table.AddRow(
            Labels.Of(app.Kind),
            Markup.Escape(layout.ProjectPath(app)),
            layout.ApplicationLayer,
            port is { } p ? $"http://localhost:{p.Http}, https://localhost:{p.Https}" : "",
            Markup.Escape(string.Join(", ", new[] {
                mode,
                app.Container ? "container" : null,
                app.ApiLambda ? "API Lambda" : null,
                app.ResponseStreaming ? "response-streaming Lambda" : null,
                app.EventLambda ? "scheduled Lambda" : null
            }.OfType<string>())));
    }
}
