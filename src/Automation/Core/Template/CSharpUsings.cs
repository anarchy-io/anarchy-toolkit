namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>Orders the leading <c>using</c> directives of generated C# the way <c>dotnet format</c> does.</summary>
/// <remarks>
/// Matches the bundled <c>.editorconfig</c> (<c>dotnet_sort_system_directives_first = false</c>): plain directives
/// first, then <c>using static</c>, then aliases, each group in ordinal case-insensitive order with an ordinal
/// tie-break. Duplicates and blank lines inside the block are removed.
/// </remarks>
internal static class CSharpUsings
{
    private const string Using = "using ";
    private const string Static = "using static ";

    /// <summary>The text with its leading block of <c>using</c> directives sorted.</summary>
    public static string Sort(string text)
    {
        var lines = text.Split('\n');
        var end = 0;
        var lastUsing = -1;
        while (end < lines.Length && (IsUsing(lines[end]) || string.IsNullOrWhiteSpace(lines[end])))
        {
            if (IsUsing(lines[end]))
            {
                lastUsing = end;
            }

            end++;
        }

        if (lastUsing < 0)
        {
            return text;
        }

        var sorted = lines[..(lastUsing + 1)]
            .Where(IsUsing)
            .Select(line => line.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(Group)
            .ThenBy(Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(Name, StringComparer.Ordinal);
        return string.Join('\n', sorted.Concat(lines[(lastUsing + 1)..]));
    }

    private static bool IsUsing(string line) => line.StartsWith(Using, StringComparison.Ordinal) && line.TrimEnd().EndsWith(';');

    private static int Group(string line) =>
        line.StartsWith(Static, StringComparison.Ordinal) ? 1 : line.Contains('=', StringComparison.Ordinal) ? 2 : 0;

    private static string Name(string line) =>
        (line.StartsWith(Static, StringComparison.Ordinal) ? line[Static.Length..] : line[Using.Length..]).TrimEnd(';').Trim();
}
