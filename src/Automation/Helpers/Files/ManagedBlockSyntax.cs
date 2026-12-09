namespace Anarchy.Toolkit.Automation.Helpers.Files;

/// <summary>
/// How the markers of a managed block are written in a file: a line comment (<c>#</c>) or an XML comment.
/// </summary>
/// <param name="Open">The comment opening, such as <c>#</c> or <c>&lt;!--</c>.</param>
/// <param name="Close">The comment closing; empty for line comments.</param>
public sealed record ManagedBlockSyntax(string Open, string Close)
{
    /// <summary>Markers as <c>#</c> line comments: Makefiles, shell scripts, <c>.gitignore</c>, <c>.editorconfig</c>.</summary>
    public static ManagedBlockSyntax Hash { get; } = new("#", "");

    /// <summary>Markers as XML comments: <c>nuget.config</c>, <c>SonarLint.xml</c>.</summary>
    public static ManagedBlockSyntax Xml { get; } = new("<!--", "-->");

    /// <summary>The begin marker written when the packaged text has none.</summary>
    public string Begin => Wrap(">>> anarchy-toolkit: managed by 'make boilerplate'; edit outside the block >>>");

    /// <summary>The end marker written when the packaged text has none.</summary>
    public string End => Wrap("<<< anarchy-toolkit <<<");

    /// <summary>Whether <paramref name="line"/> begins a managed block (leading whitespace is ignored).</summary>
    /// <param name="line">The line.</param>
    /// <returns><see langword="true"/> for a begin marker.</returns>
    public bool IsBegin(string line) => line.TrimStart().StartsWith(Open + " >>> anarchy-toolkit", StringComparison.Ordinal);

    /// <summary>Whether <paramref name="line"/> ends a managed block (leading whitespace is ignored).</summary>
    /// <param name="line">The line.</param>
    /// <returns><see langword="true"/> for an end marker.</returns>
    public bool IsEnd(string line) => line.TrimStart().StartsWith(Open + " <<< anarchy-toolkit", StringComparison.Ordinal);

    private string Wrap(string text) => Close.Length == 0 ? $"{Open} {text}" : $"{Open} {text} {Close}";
}
