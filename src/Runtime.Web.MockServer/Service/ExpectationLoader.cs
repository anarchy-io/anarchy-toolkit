using Anarchy.Toolkit.Runtime.Web.MockServer.Entity;
using Microsoft.Extensions.FileSystemGlobbing;
using System.Text.Json;

namespace Anarchy.Toolkit.Runtime.Web.MockServer.Service;

/// <summary>
/// Loads <see cref="MockExpectation"/>s from JSON files, each holding one expectation or an array of them.
/// </summary>
public static class ExpectationLoader
{
    /// <summary>The outcome of loading a set of sources.</summary>
    /// <param name="Expectations">Every expectation loaded, in file order.</param>
    /// <param name="Files">Each file read and how many expectations it held.</param>
    /// <param name="Errors">Files that could not be read or parsed, with the reason.</param>
    public sealed record Result(
        IReadOnlyList<MockExpectation> Expectations,
        IReadOnlyList<(string File, int Count)> Files,
        IReadOnlyList<(string Source, string Error)> Errors)
    {
        /// <summary>Unsupported or unknown members found while loading.</summary>
        public IReadOnlyList<(string Source, string Warning)> Warnings { get; init; } = [];
    }

    /// <summary>
    /// Expands <paramref name="sources"/> into files: a file is used as-is, a directory contributes every <c>*.json</c>
    /// below it, and anything else is a glob pattern (e.g. <c>mocks/**/*.json</c>) relative to the current directory.
    /// </summary>
    /// <param name="sources">The sources.</param>
    /// <returns>The files, sorted and without duplicates, and the sources that matched nothing.</returns>
    public static (IReadOnlyList<string> Files, IReadOnlyList<string> Missing) Resolve(IEnumerable<string> sources)
    {
        var files = new SortedSet<string>(StringComparer.Ordinal);
        var missing = new List<string>();

        foreach (var source in sources)
        {
            var before = files.Count;
            var full = Path.GetFullPath(source);
            if (File.Exists(full))
            {
                files.Add(full);
            }
            else if (Directory.Exists(full))
            {
                files.UnionWith(Directory.EnumerateFiles(full, "*.json", SearchOption.AllDirectories));
            }
            else
            {
                var (root, pattern) = SplitGlob(source);
                if (Directory.Exists(root))
                {
                    var matcher = new Matcher(StringComparison.OrdinalIgnoreCase).AddInclude(pattern);
                    files.UnionWith(matcher.GetResultsInFullPath(root));
                }
            }
            if (files.Count == before)
            {
                missing.Add(source);
            }
        }

        return (files.ToList(), missing);
    }

    /// <summary>
    /// Loads every expectation from <paramref name="sources"/> (see <see cref="Resolve"/>).
    /// </summary>
    /// <param name="sources">Files, directories or glob patterns.</param>
    /// <returns>The expectations, the files read and the errors.</returns>
    public static Result Load(IEnumerable<string> sources) => Load(sources, strict: false);

    /// <summary>Loads sources and optionally rejects files with unsupported members.</summary>
    /// <param name="sources">Files, directories or glob patterns.</param>
    /// <param name="strict">Reject files with validation warnings.</param>
    /// <returns>The expectations and diagnostics.</returns>
    public static Result Load(IEnumerable<string> sources, bool strict) => Load(sources, strict, out _);

    internal static Result Load(IEnumerable<string> sources, bool strict, out bool hasNullEnvelopeMember)
    {
        var (files, missing) = Resolve(sources);
        var expectations = new List<MockExpectation>();
        var loaded = new List<(string, int)>();
        var errors = missing.Select(source => (source, "matched no file")).ToList();
        var warnings = new List<(string Source, string Warning)>();
        hasNullEnvelopeMember = false;

        foreach (var file in files)
        {
            IReadOnlyList<string> fileWarnings = [];
            var hasNullMember = false;
            try
            {
                var fromFile = Parse(File.ReadAllText(file), MockServerJson.DisplayPath(file), strict, out fileWarnings, out hasNullMember);
                expectations.AddRange(fromFile);
                loaded.Add((file, fromFile.Count));
            }
            catch (Exception exception) when (exception is JsonException or IOException or InvalidDataException)
            {
                errors.Add((file, exception.Message));
                hasNullEnvelopeMember |= hasNullMember;
            }
            warnings.AddRange(fileWarnings.Select(warning => (file, warning)));
        }

        return new Result(expectations, loaded, errors) { Warnings = warnings };
    }

    /// <summary>
    /// Parses one expectation or an array of them.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="source">Recorded as each expectation's <see cref="MockExpectation.Source"/>, suffixed with its index.</param>
    /// <returns>The expectations.</returns>
    /// <exception cref="JsonException">The JSON is invalid.</exception>
    /// <exception cref="InvalidDataException">The JSON is neither an object nor an array of objects, or <c>httpRequest</c> or <c>httpResponse</c> is null.</exception>
    public static IReadOnlyList<MockExpectation> Parse(string json, string source = "runtime") =>
        Parse(json, source, strict: false, out _);

    /// <summary>Parses expectations, reporting unsupported members and optionally rejecting them.</summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="source">The source name.</param>
    /// <param name="strict">Reject validation warnings.</param>
    /// <param name="warnings">Validation warnings, including expectation index and member path.</param>
    /// <returns>The expectations.</returns>
    public static IReadOnlyList<MockExpectation> Parse(string json, string source, bool strict, out IReadOnlyList<string> warnings) =>
        Parse(json, source, strict, out warnings, out _);

    private static IReadOnlyList<MockExpectation> Parse(string json, string source, bool strict,
        out IReadOnlyList<string> warnings, out bool hasNullEnvelopeMember)
    {
        hasNullEnvelopeMember = false;
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;
        var elements = root.ValueKind switch
        {
            JsonValueKind.Array => root.EnumerateArray().ToList(),
            JsonValueKind.Object => [root],
            _ => throw new InvalidDataException("Expected an expectation object or an array of them."),
        };

        warnings = ExpectationValidation.Validate(elements);
        if (strict && warnings.Count > 0)
        {
            throw new InvalidDataException(string.Join("; ", warnings));
        }

        var expectations = new List<MockExpectation>(elements.Count);
        for (var index = 0; index < elements.Count; index++)
        {
            var expectation = elements[index].Deserialize<MockExpectation>(MockServerJson.Options)
                              ?? throw new InvalidDataException($"Expectation #{index} is null.");
            // An explicit null overrides the property initializer; omitted members keep their defaults.
            if (expectation.HttpRequest is null || expectation.HttpResponse is null)
            {
                hasNullEnvelopeMember = true;
                throw new InvalidDataException($"Expectation #{index}: httpRequest and httpResponse must not be null.");
            }

            expectation.Source = elements.Count == 1 ? source : $"{source}#{index}";
            expectations.Add(expectation);
        }

        return expectations;
    }

    internal static (string Root, string Pattern) SplitGlob(string glob)
    {
        var parts = glob.Replace('\\', '/').Split('/');
        var firstWildcard = Array.FindIndex(parts, p => p.IndexOfAny(['*', '?', '[', '{']) >= 0);
        if (firstWildcard <= 0)
        {
            return firstWildcard == 0 ? (Directory.GetCurrentDirectory(), glob) : (Path.GetDirectoryName(Path.GetFullPath(glob)) ?? ".", Path.GetFileName(glob));
        }

        var root = string.Join('/', parts[..firstWildcard]);
        var pathRoot = Path.GetPathRoot(glob);
        if (Path.IsPathFullyQualified(glob) && pathRoot is not null && root.Length < pathRoot.Length)
        {
            root = pathRoot;
        }

        return (Path.GetFullPath(root.Length == 0 ? "/" : root), string.Join('/', parts[firstWildcard..]));
    }
}
