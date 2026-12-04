using System.Text.RegularExpressions;
using static Anarchy.Toolkit.Automation.Core.Service.ReleaseVersionTasks;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Builds package release notes from the commits affecting each package.
/// </summary>
/// <remarks>
/// Works with <see cref="ReleaseVersionTasks"/>: <see cref="Collect"/> gathers commit titles and bodies from a release
/// range, <see cref="Plan"/> turns them into release-notes edits, and <see cref="AddEntry"/> edits a single document.
/// </remarks>
public static partial class ReleaseNotesTasks
{
    /// <summary>
    /// Collects the commit titles and bodies for the packages affected by a Git range, including dependents, keyed by
    /// project path. Each commit is attributed to the packages it affects compared to its first parent; release bump
    /// commits are skipped. A returned message contains the title and, when present, the body separated by a newline.
    /// </summary>
    /// <param name="root">The repository root.</param>
    /// <param name="projects">The packable projects of the solution.</param>
    /// <param name="baseRef">The Git reference the range starts from (exclusive), e.g. the last release tag.</param>
    /// <param name="headRef">The Git reference the range ends at (inclusive).</param>
    /// <returns>The distinct commit messages, oldest first, keyed by project path (case-insensitive).</returns>
    /// <exception cref="System.InvalidOperationException">
    /// Thrown when <paramref name="baseRef"/> is not an ancestor of <paramref name="headRef"/>, or Git fails.
    /// </exception>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Collect(
        string root, IReadOnlyCollection<Project> projects, string baseRef, string headRef)
    {
        var baseline = ResolveCommit(root, baseRef);
        var head = ResolveCommit(root, headRef);
        Git(root, "merge-base", "--is-ancestor", baseline, head);
        var affected = DetectAffectedProjects(root, projects, baseline, head)
            .ToDictionary(p => p.Path, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
        if (affected.Count == 0)
        {
            return new Dictionary<string, IReadOnlyList<string>>();
        }

        // NUL delimiters keep commit metadata and full messages separate. A merge is compared
        // to its first parent; commits on merged branches are also included in the range.
        var log = Git(root, "log", "--reverse", "--topo-order", "-z", "--format=%H%x00%P%x00%B", $"{baseline}..{head}");
        var fields = log.Length == 0 ? [] : log[..^1].Split('\0');
        if (fields.Length % 3 != 0)
        {
            throw new InvalidOperationException("Could not parse Git commit history for release notes.");
        }

        for (var i = 0; i < fields.Length; i += 3)
        {
            var commit = fields[i];
            var parent = fields[i + 1].Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            var message = fields[i + 2].TrimEnd('\r', '\n');
            var titleEnd = message.IndexOf('\n');
            var title = (titleEnd < 0 ? message : message[..titleEnd]).TrimEnd('\r').Trim();
            var body = "";
            if (titleEnd >= 0)
            {
                body = message[(titleEnd + 1)..];
                if (body.StartsWith("\r\n", StringComparison.Ordinal))
                {
                    body = body[2..];
                }
                else if (body.StartsWith('\n') || body.StartsWith('\r'))
                {
                    body = body[1..];
                }

                body = body.TrimEnd('\r', '\n');
            }
            var releaseNote = body.Length == 0 ? title : $"{title}\n{body}";
            if (parent == null || title.Length == 0 ||
                title.Equals("chore(release): Bump affected packages", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var commitProjects = DetectAffectedProjects(root, projects, parent, commit);
            foreach (var project in commitProjects)
            {
                if (affected.TryGetValue(project.Path, out var messages) && !messages.Contains(releaseNote, StringComparer.Ordinal))
                {
                    messages.Add(releaseNote);
                }
            }
        }
        return affected.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Plans the release-notes edits, keyed by file path, without writing any files: each package with
    /// <paramref name="messages"/> gets an entry for its current version in the <c>RELEASE-NOTES.md</c> next to its
    /// project (created when <paramref name="read"/> returns null). Files that already list the version are left out.
    /// </summary>
    /// <param name="projects">The projects, with their current versions.</param>
    /// <param name="messages">The commit messages keyed by project path, as returned by <see cref="Collect"/>.</param>
    /// <param name="read">Reads a release-notes file, or returns <see langword="null"/> when it does not exist.</param>
    /// <returns>The new release-notes contents, keyed by file path.</returns>
    /// <exception cref="System.InvalidOperationException">Thrown when <see cref="AddEntry"/> fails for a file.</exception>
    public static IReadOnlyDictionary<string, string> Plan(
        IReadOnlyCollection<Project> projects, IReadOnlyDictionary<string, IReadOnlyList<string>> messages,
        Func<string, string?> read)
    {
        var edits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in projects.Where(p => messages.ContainsKey(p.Path)))
        {
            var path = Path.Combine(Path.GetDirectoryName(project.Path)!, "RELEASE-NOTES.md");
            var content = read(path) ?? "";
            var updated = AddEntry(content, project.Version, messages[project.Path]);
            if (updated != content)
            {
                edits.Add(path, updated);
            }
        }
        return edits;
    }

    /// <summary>
    /// Adds an entry at the beginning of the <c>## Releases</c> section (appended when missing), unless that version
    /// is already listed. Code fences are ignored, and the document's line endings are kept.
    /// </summary>
    /// <param name="readme">The document content.</param>
    /// <param name="version">The release version, used as the <c>###</c> heading.</param>
    /// <param name="subjects">The commit messages, listed as title bullets with optional Markdown body blockquotes (deduplicated).</param>
    /// <returns>The updated content, or <paramref name="readme"/> unchanged when the version is already listed.</returns>
    /// <exception cref="System.InvalidOperationException">
    /// Thrown when the document has more than one Releases section, or <paramref name="subjects"/> has no non-blank subject.
    /// </exception>
    public static string AddEntry(string readme, string version, IReadOnlyList<string> subjects)
    {
        var newline = readme.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var sectionStart = -1;
        var sectionEnd = readme.Length;
        var inFence = false;
        char fenceChar = '\0';
        var fenceLength = 0;
        var versionFound = false;
        foreach (Match line in LinePattern().Matches(readme))
        {
            if (line.Length == 0)
            {
                continue;
            }

            var text = line.Value.TrimEnd('\r', '\n');
            var fence = FencePattern().Match(text);
            if (fence.Success)
            {
                var marker = fence.Groups[1].Value;
                if (!inFence) { inFence = true; fenceChar = marker[0]; fenceLength = marker.Length; }
                else if (marker[0] == fenceChar && marker.Length >= fenceLength)
                {
                    inFence = false;
                }

                continue;
            }
            if (inFence)
            {
                continue;
            }

            if (ReleasesHeadingPattern().IsMatch(text))
            {
                if (sectionStart >= 0)
                {
                    throw new InvalidOperationException("Document contains more than one Releases section.");
                }

                sectionStart = line.Index + line.Length;
                continue;
            }
            if (sectionStart < 0)
            {
                continue;
            }

            if (SectionHeadingPattern().IsMatch(text)) { sectionEnd = line.Index; break; }
            if (Regex.IsMatch(text, @"^ {0,3}###[ \t]+\[?v?" + Regex.Escape(version) + @"(?=$|[\]\s#])", RegexOptions.IgnoreCase,
                    RegexTimeout))
            {
                versionFound = true;
            }
        }
        if (versionFound)
        {
            return readme;
        }

        var entries = subjects.Select(subject => {
            var separator = subject.IndexOfAny(['\r', '\n']);
            var title = ControlCharactersPattern().Replace((separator < 0 ? subject : subject[..separator]).Trim(), " ").Trim();
            if (title.Length == 0)
            {
                return "";
            }

            var bodyStart = separator < 0 ? subject.Length : separator + 1;
            if (separator >= 0 && subject[separator] == '\r' && bodyStart < subject.Length && subject[bodyStart] == '\n')
            {
                bodyStart++;
            }

            var body = subject[bodyStart..].TrimEnd('\r', '\n');
            if (string.IsNullOrWhiteSpace(body))
            {
                return "- " + title;
            }

            var quotedBody = string.Join(newline, NewlinePattern().Split(body)
                        .Select(line => line.Length == 0 ? "  >" : "  > " + line));
            return $"- {title}{newline}{quotedBody}";
        })
            .Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
        if (entries.Length == 0)
        {
            throw new InvalidOperationException($"No commit messages found for release {version}.");
        }

        var entry = $"### {version}{newline}{newline}" + string.Join(newline, entries) + newline;
        if (sectionStart < 0)
        {
            var separator = newline + newline;
            if (readme.Length == 0)
            {
                separator = "";
            }
            else if (readme.EndsWith(newline, StringComparison.Ordinal))
            {
                separator = newline;
            }

            return readme + separator + "## Releases" + newline + newline + entry;
        }
        var prefix = sectionStart > 0 && readme[sectionStart - 1] != '\n' ? newline : "";
        var suffix = sectionStart == sectionEnd || !readme.AsSpan(sectionStart).StartsWith(newline) ? newline : "";
        return readme[..sectionStart] + prefix + newline + entry + suffix + readme[sectionStart..];
    }

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    [GeneratedRegex(@"(?m)^[^\r\n]*(?:\r?\n|$)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LinePattern();

    [GeneratedRegex(@"^ {0,3}(`{3,}|~{3,})", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FencePattern();

    [GeneratedRegex(@"^ {0,3}##[ \t]+Releases[ \t]*#*[ \t]*$", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReleasesHeadingPattern();

    [GeneratedRegex(@"^ {0,3}#{1,2}[ \t]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SectionHeadingPattern();

    [GeneratedRegex(@"[\x00-\x1f]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ControlCharactersPattern();

    [GeneratedRegex(@"\r\n|\r|\n", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NewlinePattern();
}
