namespace Anarchy.Toolkit.Runtime.Cli.Command;

/// <summary>
/// The command-line usage shown by <c>--help</c>.
/// </summary>
/// <param name="Title">The heading above the commands, e.g. <c>my-tool commands</c>.</param>
/// <param name="Commands">The commands, in display order.</param>
/// <param name="Note">An optional closing remark, or <see langword="null"/> for none.</param>
public sealed record CliUsage(string Title, IReadOnlyList<CliCommandUsage> Commands, string? Note = null)
{
    /// <summary>Extra headed paragraphs shown after the commands (shared options, for example).</summary>
    public IReadOnlyList<CliUsageSection> Sections { get; init; } = [];
}

/// <summary>One command line in the usage.</summary>
/// <param name="Usage">The full invocation, e.g. <c>my-tool greet &lt;name&gt;</c>.</param>
/// <param name="Description">What the invocation does.</param>
public sealed record CliCommandUsage(string Usage, string Description);

/// <summary>A headed paragraph of the usage.</summary>
/// <param name="Heading">The heading.</param>
/// <param name="Text">The paragraph.</param>
public sealed record CliUsageSection(string Heading, string Text);
