using AwesomeAssertions;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Documentation;

public class AdoptionAdvisorTest
{
    [Fact]
    public void Questions_AreReachableWithoutCyclesUsingAdvisorFallbackSemantics()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(AdvisorPath()));
        var questions = document.RootElement.GetProperty("questions").EnumerateArray().ToArray();
        var byId = questions.ToDictionary(question => question.GetProperty("id").GetString()!, StringComparer.Ordinal);
        var start = document.RootElement.GetProperty("start").GetString()!;

        byId.ContainsKey(start).Should().BeTrue();
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        pending.Push(start);

        while (pending.TryPop(out var id))
        {
            if (!reachable.Add(id))
            {
                continue;
            }

            byId.ContainsKey(id).Should().BeTrue($"the advisor can route to question '{id}'");
            foreach (var next in PossibleNextQuestions(byId[id], questions))
            {
                pending.Push(next);
            }
        }

        reachable.Should().BeEquivalentTo(byId.Keys);
        HasCycle(start, byId, questions, new(StringComparer.Ordinal), new(StringComparer.Ordinal)).Should().BeFalse();
    }

    [Fact]
    public void Suggestions_ReferenceExistingPackagesAndDocumentationPages()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(AdvisorPath()));
        var root = RepositoryRoot();

        foreach (var question in document.RootElement.GetProperty("questions").EnumerateArray())
        {
            foreach (var answer in question.GetProperty("answers").EnumerateArray())
            {
                foreach (var suggestion in answer.GetProperty("suggestions").EnumerateArray())
                {
                    if (suggestion.TryGetProperty("packages", out var packages))
                    {
                        foreach (var package in packages.EnumerateArray())
                        {
                            var packageId = package.GetString()!;
                            var project = Path.Combine(root, "src", packageId, packageId + ".csproj");
                            File.Exists(project).Should().BeTrue($"'{packageId}' should be a current toolkit package");
                        }
                    }

                    if (suggestion.TryGetProperty("link", out var link))
                    {
                        var linkValue = link.GetString()!;
                        if (!Uri.TryCreate(linkValue, UriKind.Absolute, out _))
                        {
                            var target = ResolveDocumentationLink(root, linkValue);
                            File.Exists(target).Should().BeTrue($"advisor link '{linkValue}' should resolve to a documentation source");
                        }
                    }
                }
            }
        }
    }

    private static IEnumerable<string> PossibleNextQuestions(JsonElement question, JsonElement[] questions)
    {
        var answers = question.GetProperty("answers").EnumerateArray().ToArray();
        var hasAnswerWithoutNext = false;

        foreach (var answer in answers)
        {
            if (!answer.TryGetProperty("next", out var next))
            {
                hasAnswerWithoutNext = true;
                continue;
            }

            if (next.ValueKind == JsonValueKind.String)
            {
                yield return next.GetString()!;
            }
        }

        // The script checks selected answers in file order, then q.next, then the next question in the file.
        // Every answer can be selected on its own, so answer-specific routes and a fallback are both possible.
        if (hasAnswerWithoutNext)
        {
            if (question.TryGetProperty("next", out var questionNext))
            {
                if (questionNext.ValueKind == JsonValueKind.String)
                {
                    yield return questionNext.GetString()!;
                }
            }
            else
            {
                var questionId = question.GetProperty("id").GetString();
                var index = Array.FindIndex(questions, candidate => candidate.GetProperty("id").GetString() == questionId);
                if (index + 1 < questions.Length)
                {
                    yield return questions[index + 1].GetProperty("id").GetString()!;
                }
            }
        }
    }

    private static bool HasCycle(
        string id,
        IReadOnlyDictionary<string, JsonElement> byId,
        JsonElement[] questions,
        HashSet<string> visiting,
        HashSet<string> visited)
    {
        if (visited.Contains(id))
        {
            return false;
        }

        if (!visiting.Add(id))
        {
            return true;
        }

        foreach (var next in PossibleNextQuestions(byId[id], questions))
        {
            if (HasCycle(next, byId, questions, visiting, visited))
            {
                return true;
            }
        }

        visiting.Remove(id);
        visited.Add(id);
        return false;
    }

    private static string ResolveDocumentationLink(string root, string link)
    {
        if (Uri.TryCreate(link, UriKind.Absolute, out _))
        {
            return link;
        }

        var path = link.Split('#')[0];

        if (path.StartsWith("packages/", StringComparison.Ordinal))
        {
            var packageId = path["packages/".Length..].Trim('/');
            return Path.Combine(root, "src", packageId, "README.md");
        }

        var docsPath = Path.Combine(root, "docs", "portal", path.Replace('/', Path.DirectorySeparatorChar));
        if (path.EndsWith("/", StringComparison.Ordinal))
        {
            return Path.Combine(docsPath, "README.md");
        }

        return Path.ChangeExtension(docsPath, ".md");
    }

    private static string AdvisorPath() => Path.Combine(RepositoryRoot(), "docs", "portal", "assets", "data", "adoption-advisor.json");

    private static string RepositoryRoot([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "..", ".."));
}
