using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Helpers.Banners;
using Anarchy.Toolkit.Core.Helpers.Ports;
using Spectre.Console;

namespace Anarchy.Toolkit.Automation.Build.Cli.Wizard;

/// <summary>
/// An <see cref="IWizardPrompter"/> on Spectre.Console: validated prompts, selection lists, tables and spinners.
/// User-supplied text is markup-escaped. The banner is skipped when output is redirected, and progress falls back to
/// plain lines when the console is not interactive.
/// </summary>
/// <remarks>
/// This is the prompter used by <see cref="Service.ToolApplication.CreateDefault"/>. Tests typically substitute their own
/// <see cref="IWizardPrompter"/> instead, or pass a Spectre.Console test console to this class.
/// </remarks>
/// <param name="console">The Spectre.Console console all prompts and output go to.</param>
/// <example>
/// <code language="csharp">
/// var prompter = new SpectreWizardPrompter(Spectre.Console.AnsiConsole.Console);
/// var plan = new BootstrapWizard(prompter).Run();
/// </code>
/// </example>
public sealed class SpectreWizardPrompter(IAnsiConsole console) : IWizardPrompter
{
    /// <inheritdoc/>
    public void ShowBanner() => new ConsoleBannerOptions().Write(console);

    /// <inheritdoc/>
    public void ShowWelcome(string title, string description)
    {
        console.WriteLine();
        console.Write(new Rule($"[bold yellow]{Markup.Escape(title)}[/]").LeftJustified());
        console.MarkupLine($"[grey]{Markup.Escape(description)}[/]");
    }

    /// <inheritdoc/>
    public void ShowSection(string title, string? description = null)
    {
        console.WriteLine();
        console.Write(new Rule($"[bold cyan]{Markup.Escape(title)}[/]").LeftJustified());
        if (description is not null) console.MarkupLine($"[grey]{Markup.Escape(description)}[/]");
    }

    /// <inheritdoc/>
    public void ShowHelp()
    {
        var commands = new (string Usage, string Description)[] {
            ("anarchy-toolkit bootstrap", "Guided setup of a new solution."),
            ("anarchy-toolkit bootstrap <name> [--output <dir>] [--with-skills] [--no-tests] [--with-mock-server] [--isolated-app-settings] [layout options] [--save-preferences]", "Create a solution without prompts."),
            ("anarchy-toolkit scaffold", "Guided addition of an API, job, UI or test project."),
            ("anarchy-toolkit scaffold api|job|ui <Name> [--container] [--lambda-api|--lambda-event] [--job-mode worker|once] [--swagger|--no-swagger] [--swagger-theme|--no-swagger-theme] [layout options] [--save-preferences]", "Add an application without prompts; options apply to supported kinds."),
            ("anarchy-toolkit scaffold library <Name> --layer <Layer> [layout options] [--dry-run] [--save-preferences]", "Add a library in a configured layer."),
            ("anarchy-toolkit scaffold tests [unit|integration|endtoend] [layout options] [--dry-run] [--save-preferences]", "Add a test project; without a kind, choose interactively."),
            ("anarchy-toolkit config show|set <key> <json-value>|unset <key>|configure [--output <dir>]", "Show or edit optional solution preferences."),
            ("anarchy-toolkit skills install [--output <dir>]", "Install agent skills into the first configured destination."),
            ("anarchy-toolkit boilerplate list", "List packaged boilerplate files."),
            ("anarchy-toolkit boilerplate show <path>", "Print a packaged file."),
            ("anarchy-toolkit boilerplate diff [<path>...]", "Compare solution files with the packaged copies; exit 1 if different."),
            ("anarchy-toolkit [--help]", "Show this help.")
        };
        const string layout = "--layout monorepo|single-app|packages, --application-folder <name>, --layering folder|prefix, --layering-layers <JSON array>, --layering-root <path>, --layering-library-root <path>, --layering-application-folders <JSON object>";
        const string note = "Existing files are never overwritten. Preferences are saved only when requested. The .NET 10 SDK is required.";

        if (!console.Profile.Capabilities.Interactive)
        {
            var output = console.Profile.Out.Writer;
            output.WriteLine("Anarchy toolkit commands:");
            foreach (var (usage, description) in commands)
            {
                output.WriteLine(usage);
                output.WriteLine("  " + description);
            }
            output.WriteLine("Layout options: " + layout);
            output.WriteLine(note);
            output.Flush();
            return;
        }

        console.WriteLine();
        console.Write(new Rule("[bold yellow]Anarchy toolkit commands[/]").LeftJustified());
        foreach (var (usage, description) in commands)
        {
            console.WriteLine();
            console.MarkupLine($"[bold cyan]{Markup.Escape(usage)}[/]");
            console.MarkupLine($"  [grey]{Markup.Escape(description)}[/]");
        }
        console.WriteLine();
        console.MarkupLine("[bold yellow]Layout options[/]");
        console.MarkupLine(Markup.Escape(layout));
        console.WriteLine();
        console.MarkupLine($"[grey]{Markup.Escape(note)}[/]");
    }

    /// <inheritdoc/>
    public string Ask(string prompt, string? defaultValue, Func<string, string?> validate)
    {
        console.WriteLine();
        var textPrompt = new TextPrompt<string>("[bold cyan]" + Markup.Escape(prompt) + "[/]:")
            .Validate(answer => validate(answer.Trim()) is { } error
                ? ValidationResult.Error("[red]" + Markup.Escape(error) + "[/]")
                : ValidationResult.Success());
        if (defaultValue == "") textPrompt.AllowEmpty();
        else if (defaultValue is not null) textPrompt.DefaultValue(defaultValue);

        return console.Prompt(textPrompt).Trim();
    }

    /// <inheritdoc/>
    public bool Confirm(string prompt, bool defaultValue)
    {
        console.WriteLine();
        return console.Confirm("[bold cyan]" + Markup.Escape(prompt) + "[/]", defaultValue);
    }

    /// <inheritdoc/>
    public T SelectOne<T>(string title, IReadOnlyList<T> choices, Func<T, string> label) where T : notnull
    {
        console.WriteLine();
        return console.Prompt(new SelectionPrompt<T> { DefaultValue = choices[0] }
            .Title("[bold cyan]" + Markup.Escape(title) + "[/]")
            .UseConverter(choice => Markup.Escape(label(choice)))
            .AddChoices(choices));
    }

    /// <inheritdoc/>
    public IReadOnlyList<T> SelectMany<T>(string title, IReadOnlyList<T> choices, Func<T, string> label) where T : notnull
    {
        console.WriteLine();
        return console.Prompt(new MultiSelectionPrompt<T>()
            .Title("[bold cyan]" + Markup.Escape(title) + "[/]")
            .NotRequired()
            .InstructionsText("[grey](Space to toggle, Enter to accept; select none to skip)[/]")
            .UseConverter(choice => Markup.Escape(label(choice)))
            .AddChoices(choices));
    }

    /// <inheritdoc/>
    public void ShowPlan(SolutionPlan plan)
    {
        console.WriteLine();
        console.MarkupLine($"[bold]{Markup.Escape(plan.Name)}[/] in [blue]{Markup.Escape(plan.RootDirectory)}[/]");
        console.MarkupLine($"[grey]Layering by {(plan.Layout.Mode == LayeringMode.Folder ? "folder" : "name prefix")}: {Markup.Escape(string.Join(" < ", plan.Layout.Layers))}[/]");

        var table = NewProjectTable();
        table.AddRow("build", "build/_build.csproj", "", "", "");
        foreach (var layer in plan.Layout.LibraryLayers)
            table.AddRow(plan.Layout.IsPackages ? "package" : "library", Markup.Escape(plan.Layout.LibraryProjectPath(layer)), Markup.Escape(layer), "", "");
        var ports = plan.Ports;
        foreach (var app in plan.Applications)
            AddApplicationRow(table, plan.Layout, app, ports.TryGetValue(app, out var port) ? port : null);
        if (plan.TestKinds.Count > 0)
            table.AddRow("tests", Markup.Escape(SolutionPlan.TestProjectPath(plan.CommonTestProject)), "", "", "");
        foreach (var kind in plan.TestKinds)
            table.AddRow("tests", Markup.Escape(SolutionPlan.TestProjectPath(kind)), "", "", "");
        if (plan.MockServer)
            table.AddRow("mock server", Markup.Escape(SolutionPlan.TestProjectPath(Core.Template.TestTemplates.MockServerProject)), "", "", "");
        console.Write(table);
        if (plan.SharedAppSettings) console.MarkupLine("[grey]With one AppSettings shared by every application[/]");
        if (plan.AgentSkills) console.MarkupLine("[grey]With the toolkit's agent skills in .agents/skills[/]");
    }

    /// <inheritdoc/>
    public void ShowScaffold(SolutionWorkspace workspace, ApplicationSpec app)
    {
        console.WriteLine();
        var table = NewProjectTable();
        var ports = LocalPorts.Assign(app.IsWebHost ? [app] : Array.Empty<ApplicationSpec>(), workspace.UsedPorts);
        AddApplicationRow(table, workspace.Layout, app, ports.TryGetValue(app, out var port) ? port : null);
        console.Write(table);
    }

    private static Table NewProjectTable() => new Table().Border(TableBorder.Rounded).BorderColor(Color.Grey)
        .AddColumns("[bold cyan]Kind[/]", "[bold cyan]Project[/]", "[bold cyan]Layer[/]", "[bold cyan]Local URLs[/]", "[bold cyan]Entry points[/]");

    private static void AddApplicationRow(Table table, SolutionLayout layout, ApplicationSpec app, (int Http, int Https)? port) =>
        table.AddRow(
            Labels.Of(app.Kind),
            Markup.Escape(layout.ProjectPath(app)),
            SolutionLayout.LayerOf(app.Kind),
            port is { } p ? $"http://localhost:{p.Http}, https://localhost:{p.Https}" : "",
            Markup.Escape(string.Join(", ", new[] { app.Kind == ApplicationKind.Job ? app.JobMode.ToString() : app.Kind == ApplicationKind.Ui && app.Container ? null : "local", app.Container ? "container" : null, app.ApiLambda ? "API Lambda" : null, app.EventLambda ? "scheduled Lambda" : null }.OfType<string>())));

    /// <inheritdoc/>
    public void RunWithProgress(string title, Action<Action<string>> action)
    {
        string? current = null;
        void Complete()
        {
            if (current is not null) console.MarkupLine($"[green]✓[/] {Markup.Escape(current)}");
        }

        if (!console.Profile.Capabilities.Interactive)
        {
            action(message => {
                Complete();
                current = message;
            });
            Complete();
            return;
        }

        console.Status().Spinner(Spinner.Known.Dots).Start(Markup.Escape(title), context => action(message => {
            Complete();
            current = message;
            context.Status(Markup.Escape(message) + "...");
        }));
        Complete();
    }

    /// <inheritdoc/>
    public void ShowNextSteps(string title, IReadOnlyList<string> steps, string? note)
    {
        console.WriteLine();
        console.Write(new Panel(new Markup(string.Join("\n", steps.Select(step => "[blue]" + Markup.Escape(step) + "[/]"))))
            .Header($"[green]{Markup.Escape(title)}[/] - next steps")
            .Border(BoxBorder.Rounded));
        if (note is not null) console.MarkupLine($"[grey]{Markup.Escape(note)}[/]");
    }

    /// <inheritdoc/>
    public void Info(string message) => console.MarkupLine(Markup.Escape(message));

    /// <inheritdoc/>
    public void Error(string message) => console.MarkupLine("[red]" + Markup.Escape(message) + "[/]");
}
