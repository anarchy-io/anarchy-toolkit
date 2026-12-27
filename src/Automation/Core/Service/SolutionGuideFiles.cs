using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Helpers.Files;
using System.Text;
using System.Text.Json;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// The root guide files a solution gets when its agent skills are first installed: an <c>AGENTS.md</c> explaining the
/// toolkit's role to coding agents, and a <c>README.md</c> mapping the projects' own READMEs. Both are written only when
/// absent and belong to the solution afterwards; only the README's map, between
/// <see cref="ReadmeMapBegin"/> and <see cref="ReadmeMapEnd"/>, is refreshed later (see <see cref="SyncReadmeMap"/>).
/// </summary>
public static class SolutionGuideFiles
{
    /// <summary>The agent instructions file at the solution root.</summary>
    public const string AgentsFile = "AGENTS.md";

    /// <summary>The README at the solution root.</summary>
    public const string ReadmeFile = "README.md";

    /// <summary>The line opening the README map block.</summary>
    public const string ReadmeMapBegin = "<!-- >>> anarchy-toolkit readmes: generated; edit outside the block >>> -->";

    /// <summary>The line closing the README map block.</summary>
    public const string ReadmeMapEnd = "<!-- <<< anarchy-toolkit readmes <<< -->";

    /// <summary>What refreshing the README map found.</summary>
    public enum ReadmeMapStatus
    {
        /// <summary>The map was stale and is rewritten (or would be, in a dry run).</summary>
        Updated,

        /// <summary>The map is already current.</summary>
        Unchanged,

        /// <summary>The solution has no root <c>README.md</c>.</summary>
        NoReadme,

        /// <summary>The README has no complete map block, so it is left untouched.</summary>
        NoMarkers
    }

    /// <summary>The outcome of refreshing the README map.</summary>
    /// <param name="Status">What the refresh found.</param>
    /// <param name="Diff">A unified diff of the README; empty unless <see cref="ReadmeMapStatus.Updated"/>.</param>
    public sealed record ReadmeMapResult(ReadmeMapStatus Status, string Diff = "");

    private static readonly string[] SkippedFolders = ["bin", "obj", "node_modules"];

    /// <summary>Writes <c>AGENTS.md</c> and <c>README.md</c> at the solution root, each only when absent.</summary>
    /// <param name="root">The solution root.</param>
    /// <param name="solutionName">The solution's name; <see langword="null"/> resolves it with <see cref="SolutionName"/>.</param>
    /// <param name="skillDirectory">The first agent skill directory, relative to the root.</param>
    /// <param name="log">Receives a line per file written.</param>
    /// <returns>The files written, relative to the root.</returns>
    public static IReadOnlyList<string> WriteIfMissing(string root, string? solutionName = null,
        string skillDirectory = AgentSkillTasks.DefaultDirectory, Action<string>? log = null)
    {
        var name = string.IsNullOrWhiteSpace(solutionName) ? SolutionName(root) : solutionName;
        var written = new List<string>();
        if (WriteNew(Path.Combine(root, AgentsFile), TemplateFiles.Render("Agents/AGENTS.md", new Dictionary<string, string>
        {
            ["SolutionName"] = name,
            ["SkillDirectory"] = skillDirectory.Replace('\\', '/').TrimEnd('/')
        })))
        {
            written.Add(AgentsFile);
        }

        if (WriteNew(Path.Combine(root, ReadmeFile), TemplateFiles.Render("Readme/Solution.md", new Dictionary<string, string>
        {
            ["SolutionName"] = name,
            ["ReadmeMap"] = ReadmeMapBlock(root)
        })))
        {
            written.Add(ReadmeFile);
        }

        foreach (var file in written)
        {
            log?.Invoke($"Created {file}");
        }

        return written;
    }

    /// <summary>
    /// Rewrites the README map block of the root <c>README.md</c>. A README without the block markers, or no README,
    /// is left untouched.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <returns><see langword="true"/> when the README changed.</returns>
    public static bool RefreshReadmeMap(string root) => SyncReadmeMap(root).Status == ReadmeMapStatus.Updated;

    /// <summary>
    /// Rewrites the README map block of the root <c>README.md</c> like <see cref="RefreshReadmeMap"/>, telling apart why
    /// nothing changed.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <param name="dryRun">Whether to only report the outcome, without writing.</param>
    /// <returns>The outcome, with the README's diff when it changed.</returns>
    public static ReadmeMapResult SyncReadmeMap(string root, bool dryRun = false)
    {
        var path = Path.Combine(root, ReadmeFile);
        if (!File.Exists(path))
        {
            return new ReadmeMapResult(ReadmeMapStatus.NoReadme);
        }

        var text = File.ReadAllText(path);
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var begin = Array.FindIndex(lines, line => line.TrimStart().StartsWith("<!-- >>> anarchy-toolkit readmes", StringComparison.Ordinal));
        if (begin < 0)
        {
            return new ReadmeMapResult(ReadmeMapStatus.NoMarkers);
        }

        var end = Array.FindIndex(lines, begin + 1, line => line.TrimStart().StartsWith("<!-- <<< anarchy-toolkit readmes", StringComparison.Ordinal));
        if (end < 0)
        {
            return new ReadmeMapResult(ReadmeMapStatus.NoMarkers);
        }

        var refreshed = string.Join("\n", lines[..begin].Append(ReadmeMapBlock(root)).Concat(lines[(end + 1)..]))
            .ReplaceLineEndings(newline);
        if (refreshed == text)
        {
            return new ReadmeMapResult(ReadmeMapStatus.Unchanged);
        }

        if (!dryRun)
        {
            File.WriteAllText(path, refreshed);
        }

        return new ReadmeMapResult(ReadmeMapStatus.Updated, UnifiedDiff.Create(ReadmeFile, text, refreshed));
    }

    /// <summary>
    /// The solution's name: the first <c>.slnx</c> or <c>.sln</c> file at the root, else the <c>Solution</c> of
    /// <c>.fallout/parameters.json</c>, else the root folder's name.
    /// </summary>
    /// <param name="root">The solution root.</param>
    /// <returns>The name, without extension.</returns>
    public static string SolutionName(string root)
    {
        var solution = new[] { "*.slnx", "*.sln" }
            .SelectMany(pattern => Directory.Exists(root) ? Directory.GetFiles(root, pattern) : [])
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
        if (solution is not null)
        {
            return Path.GetFileNameWithoutExtension(solution);
        }

        if (ParametersSolution(root) is { } configured)
        {
            return configured;
        }

        return new DirectoryInfo(Path.GetFullPath(root)).Name;
    }

    private static string? ParametersSolution(string root)
    {
        var path = Path.Combine(root, ".fallout", "parameters.json");
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty("Solution", out var value) &&
                   value.ValueKind == JsonValueKind.String &&
                   !string.IsNullOrWhiteSpace(value.GetString())
                ? Path.GetFileNameWithoutExtension(value.GetString())
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool WriteNew(string path, string content)
    {
        if (File.Exists(path))
        {
            return false;
        }

        FileHelper.WriteNewText(path, content);
        return true;
    }

    private static string ReadmeMapBlock(string root)
    {
        var builder = new StringBuilder().Append(ReadmeMapBegin).Append('\n');
        var groups = new (string Title, IEnumerable<string> Paths)[] {
            ("Source", FindReadmes(root, "src")),
            ("Tests", FindReadmes(root, "tests")),
            ("Build", File.Exists(Path.Combine(root, "build", ReadmeFile)) ? ["build/" + ReadmeFile] : [])
        };
        var any = false;
        foreach (var (title, paths) in groups)
        {
            var entries = paths.ToArray();
            if (entries.Length == 0)
            {
                continue;
            }

            builder.Append('\n').Append("### ").Append(title).Append("\n\n");
            foreach (var path in entries)
            {
                builder.Append("- [").Append(Title(root, path)).Append("](").Append(path).Append(")\n");
            }

            any = true;
        }
        if (!any)
        {
            builder.Append("\nNo project READMEs yet.\n");
        }

        return builder.Append('\n').Append(ReadmeMapEnd).ToString();
    }

    private static IEnumerable<string> FindReadmes(string root, string folder)
    {
        var start = Path.Combine(root, folder);
        if (!Directory.Exists(start))
        {
            return [];
        }

        var found = new List<string>();
        var pending = new Stack<string>([start]);
        while (pending.TryPop(out var directory))
        {
            var readme = Path.Combine(directory, ReadmeFile);
            if (File.Exists(readme))
            {
                found.Add(Path.GetRelativePath(root, readme).Replace('\\', '/'));
            }

            foreach (var child in Directory.GetDirectories(directory))
            {
                var name = Path.GetFileName(child);
                if (name.StartsWith('.') || SkippedFolders.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                pending.Push(child);
            }
        }
        return found.Order(StringComparer.OrdinalIgnoreCase);
    }

    private static string Title(string root, string path)
    {
        foreach (var line in File.ReadLines(Path.Combine(root, path)))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal) && line.Length > 2)
            {
                return line[2..].Trim();
            }
        }
        return Path.GetDirectoryName(path)?.Replace('\\', '/') ?? path;
    }
}
