namespace Anarchy.Toolkit.Runtime.Cli.Command;

/// <summary>
/// What an <see cref="ICliCommand"/> receives when it runs.
/// </summary>
/// <param name="Arguments">The arguments after the command name.</param>
/// <param name="Interactive">Whether input can be prompted for; <see langword="false"/> when input is redirected.</param>
public sealed record CliCommandContext(IReadOnlyList<string> Arguments, bool Interactive);
