using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// The scaffolding templates embedded from the project's <c>Templates/</c> folder: complete files and partials whose
/// <c>{{Name}}</c> placeholders are replaced with the values the template classes compute.
/// </summary>
/// <remarks>
/// Each template is <c>Templates/&lt;path&gt;.tpl</c>, read by its path without the extension (e.g.
/// <c>Ui/Startup.cs</c>). Line endings are normalized to <c>\n</c>. Rendering fails when a placeholder has no value or
/// a value names no placeholder, so a template and its class cannot drift apart silently.
/// </remarks>
internal static partial class TemplateFiles
{
    private const string ResourcePrefix = "Anarchy.Templates/";
    private const string Extension = ".tpl";
    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.Ordinal);

    /// <summary>The text of a template.</summary>
    /// <param name="path">The template's path under <c>Templates/</c>, without <c>.tpl</c>, e.g. <c>Ui/Startup.cs</c>.</param>
    /// <returns>The template's text, with <c>\n</c> line endings.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no such template is embedded.</exception>
    public static string Read(string path) => Cache.GetOrAdd(path, key => {
        var assembly = typeof(TemplateFiles).Assembly;
        var name = ResourcePrefix + key + Extension;
        var resource = assembly.GetManifestResourceNames()
                           .FirstOrDefault(candidate => string.Equals(candidate.Replace('\\', '/'), name, StringComparison.Ordinal))
                       ?? throw new InvalidOperationException($"No scaffolding template '{key}' is embedded.");
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    });

    /// <summary>A template with its placeholders replaced.</summary>
    /// <param name="path">The template's path under <c>Templates/</c>, without <c>.tpl</c>.</param>
    /// <param name="values">The value of each placeholder, keyed by name.</param>
    /// <returns>The rendered text.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a placeholder has no value, or a value no placeholder.</exception>
    public static string Render(string path, IReadOnlyDictionary<string, string>? values = null)
    {
        var template = Read(path);
        var supplied = values ?? new Dictionary<string, string>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var rendered = Placeholder().Replace(template, match => {
            var name = match.Groups["name"].Value;
            if (!supplied.TryGetValue(name, out var value))
            {
                throw new InvalidOperationException($"The scaffolding template '{path}' needs a value for {{{{{name}}}}}.");
            }

            used.Add(name);
            return value;
        });
        if (supplied.Keys.FirstOrDefault(key => !used.Contains(key)) is { } unused)
        {
            throw new InvalidOperationException($"The scaffolding template '{path}' has no {{{{{unused}}}}} placeholder.");
        }

        return path.EndsWith(".cs", StringComparison.Ordinal) ? CSharpUsings.Sort(rendered) : rendered;
    }

    [GeneratedRegex(@"\{\{(?<name>[A-Za-z][A-Za-z0-9_]*)\}\}")]
    private static partial Regex Placeholder();
}
