using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Build.Cli.Wizard;

/// <summary>
/// How the tool names application kinds and layering modes in prompts and tables.
/// </summary>
public static class Labels
{
    /// <summary>
    /// The short name of <paramref name="kind"/>, as used in sentences (<c>API</c>, <c>job</c>, <c>UI</c>, <c>CLI</c>).
    /// </summary>
    /// <param name="kind">The application kind.</param>
    /// <returns>The short name; the enum name for unknown values.</returns>
    public static string Of(ApplicationKind kind) => kind switch
    {
        ApplicationKind.Api => "API",
        ApplicationKind.Job => "job",
        ApplicationKind.Ui => "UI",
        ApplicationKind.Cli => "CLI",
        _ => kind.ToString()
    };

    /// <summary>
    /// A selection-list label for <paramref name="kind"/>, naming the toolkit package it builds on.
    /// </summary>
    /// <param name="kind">The application kind.</param>
    /// <returns>The label; the enum name for unknown values.</returns>
    public static string DescribeKind(ApplicationKind kind) => kind switch
    {
        ApplicationKind.Api => "API - a REST API on Anarchy.Toolkit.Runtime.Web",
        ApplicationKind.Job => "Job - a background job (or AWS Lambda function) on Anarchy.Toolkit.Runtime",
        ApplicationKind.Ui => "UI - a Blazor WebApp on Anarchy.Toolkit.Runtime.Web.Ui",
        ApplicationKind.Cli => "CLI - a command-line executable on Anarchy.Toolkit.Runtime.Cli",
        _ => kind.ToString()
    };

    /// <summary>
    /// A selection-list label for <paramref name="mode"/>, describing where projects are placed.
    /// </summary>
    /// <param name="mode">The layering mode.</param>
    /// <returns>The label; the enum name for unknown values.</returns>
    public static string DescribeMode(LayeringMode mode) => mode switch
    {
        LayeringMode.Folder => "Folders - src/Library/<Layer>, src/Apps/<Kind>/<Name>",
        LayeringMode.Prefix => "Name prefixes - src/Library.<Layer>, src/Apps.<Kind>.<Name>",
        _ => mode.ToString()
    };
}
