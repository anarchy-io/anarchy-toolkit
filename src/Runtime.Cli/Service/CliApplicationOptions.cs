namespace Anarchy.Toolkit.Runtime.Cli.Service;

/// <summary>
/// How a <see cref="CliApplication"/> presents itself in the usage.
/// </summary>
/// <param name="Name">The executable name, prefixed to every command's usage (e.g. <c>my-tool</c>).</param>
public sealed record CliApplicationOptions(string Name)
{
    /// <summary>The usage heading; <c>&lt;Name&gt; commands</c> when <see langword="null"/>.</summary>
    public string? Title { get; init; }

    /// <summary>An optional remark shown after the commands in the usage.</summary>
    public string? Note { get; init; }
}
