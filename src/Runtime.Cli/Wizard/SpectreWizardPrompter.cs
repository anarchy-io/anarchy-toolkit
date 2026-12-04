using Anarchy.Toolkit.Runtime.Cli.Command;
using Spectre.Console;

namespace Anarchy.Toolkit.Runtime.Cli.Wizard;

/// <summary>
/// An <see cref="IWizardPrompter"/> on Spectre.Console: validated prompts, selection lists, panels and spinners.
/// User-supplied text is markup-escaped, and the usage and progress fall back to plain lines when the console is not
/// interactive.
/// </summary>
/// <remarks>
/// The prompter registered by <c>ModuleCli</c>. Derive from it to add application-specific output; tests typically
/// substitute their own <see cref="IWizardPrompter"/>, or pass a Spectre.Console test console to this class.
/// </remarks>
/// <param name="console">The Spectre.Console console all prompts and output go to.</param>
/// <example>
/// <code language="csharp">
/// var prompter = new SpectreWizardPrompter(Spectre.Console.AnsiConsole.Console);
/// var name = prompter.Ask("Name", "world", answer =&gt; answer.Length &gt; 0 ? null : "Enter a name.");
/// </code>
/// </example>
public class SpectreWizardPrompter(IAnsiConsole console) : IWizardPrompter
{
    /// <summary>The console all prompts and output go to.</summary>
    protected IAnsiConsole Console { get; } = console;

    /// <inheritdoc/>
    public void ShowWelcome(string title, string description)
    {
        Console.WriteLine();
        Console.Write(new Rule($"[bold yellow]{Markup.Escape(title)}[/]").LeftJustified());
        Console.MarkupLine($"[grey]{Markup.Escape(description)}[/]");
    }

    /// <inheritdoc/>
    public void ShowSection(string title, string? description = null)
    {
        Console.WriteLine();
        Console.Write(new Rule($"[bold cyan]{Markup.Escape(title)}[/]").LeftJustified());
        if (description is not null)
        {
            Console.MarkupLine($"[grey]{Markup.Escape(description)}[/]");
        }
    }

    /// <inheritdoc/>
    public void ShowUsage(CliUsage usage)
    {
        if (!Console.Profile.Capabilities.Interactive)
        {
            var output = Console.Profile.Out.Writer;
            output.WriteLine(usage.Title + ":");
            foreach (var command in usage.Commands)
            {
                output.WriteLine(command.Usage);
                output.WriteLine("  " + command.Description);
            }
            foreach (var section in usage.Sections)
            {
                output.WriteLine(section.Heading + ": " + section.Text);
            }

            if (usage.Note is not null)
            {
                output.WriteLine(usage.Note);
            }

            output.Flush();
            return;
        }

        Console.WriteLine();
        Console.Write(new Rule($"[bold yellow]{Markup.Escape(usage.Title)}[/]").LeftJustified());
        foreach (var command in usage.Commands)
        {
            Console.WriteLine();
            Console.MarkupLine($"[bold cyan]{Markup.Escape(command.Usage)}[/]");
            Console.MarkupLine($"  [grey]{Markup.Escape(command.Description)}[/]");
        }
        foreach (var section in usage.Sections)
        {
            Console.WriteLine();
            Console.MarkupLine($"[bold yellow]{Markup.Escape(section.Heading)}[/]");
            Console.MarkupLine(Markup.Escape(section.Text));
        }
        if (usage.Note is null)
        {
            return;
        }

        Console.WriteLine();
        Console.MarkupLine($"[grey]{Markup.Escape(usage.Note)}[/]");
    }

    /// <inheritdoc/>
    public string Ask(string prompt, string? defaultValue, Func<string, string?> validate)
    {
        Console.WriteLine();
        var textPrompt = new TextPrompt<string>("[bold cyan]" + Markup.Escape(prompt) + "[/]:")
            .Validate(answer => validate(answer.Trim()) is { } error
                ? ValidationResult.Error("[red]" + Markup.Escape(error) + "[/]")
                : ValidationResult.Success());
        if (defaultValue == "")
        {
            textPrompt.AllowEmpty();
        }
        else if (defaultValue is not null)
        {
            textPrompt.DefaultValue(defaultValue);
        }

        return Console.Prompt(textPrompt).Trim();
    }

    /// <inheritdoc/>
    public bool Confirm(string prompt, bool defaultValue)
    {
        Console.WriteLine();
        return Console.Confirm("[bold cyan]" + Markup.Escape(prompt) + "[/]", defaultValue);
    }

    /// <inheritdoc/>
    public T SelectOne<T>(string title, IReadOnlyList<T> choices, Func<T, string> label) where T : notnull
    {
        Console.WriteLine();
        return Console.Prompt(new SelectionPrompt<T> { DefaultValue = choices[0] }
            .Title("[bold cyan]" + Markup.Escape(title) + "[/]")
            .UseConverter(choice => Markup.Escape(label(choice)))
            .AddChoices(choices));
    }

    /// <inheritdoc/>
    public IReadOnlyList<T> SelectMany<T>(string title, IReadOnlyList<T> choices, Func<T, string> label) where T : notnull
    {
        Console.WriteLine();
        return Console.Prompt(new MultiSelectionPrompt<T>()
            .Title("[bold cyan]" + Markup.Escape(title) + "[/]")
            .NotRequired()
            .InstructionsText("[grey](Space to toggle, Enter to accept; select none to skip)[/]")
            .UseConverter(choice => Markup.Escape(label(choice)))
            .AddChoices(choices));
    }

    /// <inheritdoc/>
    public void RunWithProgress(string title, Action<Action<string>> action)
    {
        string? current = null;
        void Complete()
        {
            if (current is not null)
            {
                Console.MarkupLine($"[green]✓[/] {Markup.Escape(current)}");
            }
        }

        if (!Console.Profile.Capabilities.Interactive)
        {
            action(message => {
                Complete();
                current = message;
            });
            Complete();
            return;
        }

        Console.Status().Spinner(Spinner.Known.Dots).Start(Markup.Escape(title), context => action(message => {
            Complete();
            current = message;
            context.Status(Markup.Escape(message) + "...");
        }));
        Complete();
    }

    /// <inheritdoc/>
    public void ShowNextSteps(string title, IReadOnlyList<string> steps, string? note)
    {
        Console.WriteLine();
        Console.Write(new Panel(new Markup(string.Join("\n", steps.Select(step => "[blue]" + Markup.Escape(step) + "[/]"))))
            .Header($"[green]{Markup.Escape(title)}[/] - next steps")
            .Border(BoxBorder.Rounded));
        if (note is not null)
        {
            Console.MarkupLine($"[grey]{Markup.Escape(note)}[/]");
        }
    }

    /// <inheritdoc/>
    public void Info(string message) => Console.MarkupLine(Markup.Escape(message));

    /// <inheritdoc/>
    public void Error(string message) => Console.MarkupLine("[red]" + Markup.Escape(message) + "[/]");
}
