using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Runtime.Cli.Wizard;

namespace Anarchy.Toolkit.Automation.Build.Cli.Wizard;

/// <summary>
/// The console interactions of the tool: the generic <see cref="IWizardPrompter"/> plus the banner, the usage and the
/// plan and scaffold previews, so the wizards and <see cref="Service.ToolApplication"/> can run against any front end
/// (including test doubles).
/// </summary>
/// <remarks>
/// <see cref="SpectreToolPrompter"/> is the production implementation. Every method is synchronous and blocks until the
/// user has answered; implementations are not expected to be thread-safe.
/// </remarks>
public interface IToolPrompter : IWizardPrompter
{
    /// <summary>
    /// Shows Anarchy's logo before a command runs. Implementations may skip it when output is redirected.
    /// </summary>
    void ShowBanner();

    /// <summary>
    /// Shows the command-line usage.
    /// </summary>
    void ShowHelp();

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
}
