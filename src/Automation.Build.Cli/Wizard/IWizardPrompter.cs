using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;

namespace Anarchy.Toolkit.Automation.Build.Cli.Wizard;

/// <summary>
/// The console interactions of the tool, abstracted so the wizards and <see cref="Service.ToolApplication"/> can run
/// against any front end (including test doubles).
/// </summary>
/// <remarks>
/// <see cref="SpectreWizardPrompter"/> is the production implementation. Every method is synchronous and blocks until the
/// user has answered; implementations are not expected to be thread-safe.
/// </remarks>
public interface IWizardPrompter
{
    /// <summary>
    /// Shows Anarchy's logo before a command runs. Implementations may skip it when output is redirected.
    /// </summary>
    void ShowBanner();

    /// <summary>
    /// Introduces a wizard with a <paramref name="title"/> and a one-line <paramref name="description"/>.
    /// </summary>
    /// <param name="title">The wizard's title.</param>
    /// <param name="description">A one-line description of what the wizard does.</param>
    void ShowWelcome(string title, string description);

    /// <summary>Separates a wizard phase or application from the preceding questions.</summary>
    /// <param name="title">The phase or application being configured.</param>
    /// <param name="description">Optional context for the questions that follow.</param>
    void ShowSection(string title, string? description = null)
    {
        Info(title);
        if (description is not null) Info(description);
    }

    /// <summary>
    /// Shows the command-line usage.
    /// </summary>
    void ShowHelp();

    /// <summary>
    /// Asks for a text answer until <paramref name="validate"/> accepts it.
    /// </summary>
    /// <param name="prompt">The question, without a trailing colon.</param>
    /// <param name="defaultValue">The answer used when the user enters nothing, or <c>null</c> for none.</param>
    /// <param name="validate">
    /// Receives the trimmed answer and returns <c>null</c> to accept it, or an error message to show before asking again.
    /// </param>
    /// <returns>The accepted, trimmed answer.</returns>
    string Ask(string prompt, string? defaultValue, Func<string, string?> validate);

    /// <summary>
    /// Asks a yes/no question, answering <paramref name="defaultValue"/> when the user just presses Enter.
    /// </summary>
    /// <param name="prompt">The question to ask.</param>
    /// <param name="defaultValue">The answer assumed when the user just presses Enter.</param>
    /// <returns><see langword="true"/> if the user answered yes; otherwise <see langword="false"/>.</returns>
    bool Confirm(string prompt, bool defaultValue);

    /// <summary>
    /// Lets the user pick one of <paramref name="choices"/>, shown through <paramref name="label"/>; the first is
    /// preselected.
    /// </summary>
    /// <typeparam name="T">The type of the choices.</typeparam>
    /// <param name="title">The question shown above the list.</param>
    /// <param name="choices">The choices to pick from; must not be empty.</param>
    /// <param name="label">Returns the text shown for a choice.</param>
    /// <returns>The chosen item.</returns>
    T SelectOne<T>(string title, IReadOnlyList<T> choices, Func<T, string> label) where T : notnull;

    /// <summary>
    /// Lets the user pick any number of <paramref name="choices"/>, including none, shown through
    /// <paramref name="label"/>.
    /// </summary>
    /// <typeparam name="T">The type of the choices.</typeparam>
    /// <param name="title">The question shown above the list.</param>
    /// <param name="choices">The choices to pick from.</param>
    /// <param name="label">Returns the text shown for a choice.</param>
    /// <returns>The chosen items, possibly empty.</returns>
    IReadOnlyList<T> SelectMany<T>(string title, IReadOnlyList<T> choices, Func<T, string> label) where T : notnull;

    /// <summary>
    /// Shows the solution about to be bootstrapped: its directory, layering and projects.
    /// </summary>
    /// <param name="plan">The plan to show.</param>
    void ShowPlan(SolutionPlan plan);

    /// <summary>
    /// Shows the project about to be added to <paramref name="workspace"/> for <paramref name="app"/>.
    /// </summary>
    /// <param name="workspace">The solution the project will be added to; used for its layout and ports in use.</param>
    /// <param name="app">The application to be added.</param>
    void ShowScaffold(SolutionWorkspace workspace, ApplicationSpec app);

    /// <summary>
    /// Runs <paramref name="action"/>, displaying the progress messages it reports through the callback it receives.
    /// </summary>
    /// <param name="title">The status shown before the first progress message.</param>
    /// <param name="action">The work to run; exceptions it throws propagate to the caller.</param>
    void RunWithProgress(string title, Action<Action<string>> action);

    /// <summary>
    /// Shows the commands to run next, after the work described by <paramref name="title"/> is done.
    /// </summary>
    /// <param name="title">What was completed, e.g. <c>MySolution is ready</c>.</param>
    /// <param name="steps">The commands to run, in order.</param>
    /// <param name="note">An optional remark shown after the steps, or <c>null</c> for none.</param>
    void ShowNextSteps(string title, IReadOnlyList<string> steps, string? note);

    /// <summary>
    /// Shows an informational message.
    /// </summary>
    /// <param name="message">The message to show.</param>
    void Info(string message);

    /// <summary>
    /// Shows an error message.
    /// </summary>
    /// <param name="message">The message to show.</param>
    void Error(string message);
}
