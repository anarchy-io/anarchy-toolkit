using Anarchy.Toolkit.Runtime.Web.MockServer.Entity;
using Anarchy.Toolkit.Runtime.Web.MockServer.Service;
using Anarchy.Toolkit.Testing.MockServer.Client;
using AwesomeAssertions.Execution;
using System.Text;
using System.Text.Json;

namespace Anarchy.Toolkit.Testing.MockServer.Assertion;

/// <summary>
/// Assertions on the requests a mock server received, from <see cref="MockServerClient"/> or a record file
/// (<see cref="RecordedRequestsFile"/>). Failures list the requests that were received.
/// </summary>
public static class RecordedRequestAssertions
{
    /// <summary>
    /// Asserts requests matching <paramref name="method"/>, <paramref name="path"/> and <paramref name="predicate"/>
    /// were received: <paramref name="times"/> times exactly, or at least once.
    /// </summary>
    /// <param name="requests">The received requests.</param>
    /// <param name="method">The HTTP method, case-insensitive.</param>
    /// <param name="path">An exact path, a <c>{param}</c> template or a regular expression.</param>
    /// <param name="times">The exact number expected; at least one when <see langword="null"/>.</param>
    /// <param name="predicate">An extra condition, e.g. on the body.</param>
    /// <returns>The matching requests.</returns>
    public static IReadOnlyList<RecordedRequest> ShouldHaveReceived(
        this IEnumerable<RecordedRequest> requests, string method, string path, int? times = null, Func<RecordedRequest, bool>? predicate = null)
    {
        var all = requests.ToList();
        var matching = Filter(all, method, path, predicate);
        if (times is { } expected ? matching.Count != expected : matching.Count == 0)
        {
            Fail($"Expected the mock server to have received {method} {path} {(times is null ? "at least once" : $"{times} time(s)")}"
                        + $"{(predicate is null ? "" : " matching the predicate")}, but it was received {matching.Count} time(s).{Describe(all)}");
        }

        return matching;
    }

    /// <summary>Asserts no request matching <paramref name="method"/>, <paramref name="path"/> and <paramref name="predicate"/> was received.</summary>
    /// <param name="requests">The received requests.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">An exact path, template or regular expression.</param>
    /// <param name="predicate">An extra condition.</param>
    public static void ShouldNotHaveReceived(
        this IEnumerable<RecordedRequest> requests, string method, string path, Func<RecordedRequest, bool>? predicate = null)
    {
        var all = requests.ToList();
        var matching = Filter(all, method, path, predicate);
        if (matching.Count > 0)
        {
            Fail($"Expected the mock server not to have received {method} {path}, but it was received {matching.Count} time(s).{Describe(all)}");
        }
    }

    /// <summary>Asserts no received request went unanswered by an expectation or middleware.</summary>
    /// <param name="requests">The received requests.</param>
    public static void ShouldAllHaveBeenMatched(this IEnumerable<RecordedRequest> requests)
    {
        var unmatched = requests.Where(r => r.IsUnmatched).ToList();
        if (unmatched.Count > 0)
        {
            Fail($"Expected every request to match an expectation, but {unmatched.Count} did not.{Describe(unmatched)}");
        }
    }

    /// <summary>
    /// Asserts no request was unmatched: none went without a matching expectation, and none was answered only by a
    /// match-all expectation (empty matcher), so a catch-all does not hide misses.
    /// </summary>
    /// <param name="requests">The received requests.</param>
    public static void ShouldHaveNoUnmatchedRequests(this IEnumerable<RecordedRequest> requests)
    {
        var unmatched = requests.Where(r => r.IsUnmatched).ToList();
        if (unmatched.Count > 0)
        {
            Fail($"Expected no unmatched requests, but {unmatched.Count} had no matching expectation or only a match-all one.{Describe(unmatched)}");
        }
    }

    /// <summary>Asserts as <see cref="ShouldHaveNoUnmatchedRequests"/> on the requests the server retained.</summary>
    /// <param name="client">The mock server client.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public static async Task AssertNoUnmatchedRequestsAsync(this MockServerClient client, CancellationToken cancellationToken = default)
    {
        var unmatched = await client.GetUnmatchedRequestsAsync(cancellationToken);
        if (unmatched.Count > 0)
        {
            Fail($"Expected no unmatched requests, but {unmatched.Count} had no matching expectation or only a match-all one.{Describe(unmatched)}");
        }
    }

    /// <summary>
    /// Asserts the expectation with <paramref name="expectationId"/> answered <paramref name="times"/> times exactly,
    /// or at least once.
    /// </summary>
    /// <param name="requests">The received requests.</param>
    /// <param name="expectationId">The expectation's <c>id</c>.</param>
    /// <param name="times">The exact number expected; at least one when <see langword="null"/>.</param>
    /// <returns>The requests it answered.</returns>
    public static IReadOnlyList<RecordedRequest> ShouldHaveBeenAnsweredBy(this IEnumerable<RecordedRequest> requests, string expectationId, int? times = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(expectationId);
        var all = requests.ToList();
        var matching = all.Where(r => string.Equals(r.MatchedExpectationId, expectationId, StringComparison.Ordinal)).ToList();
        if (times is { } expected ? matching.Count != expected : matching.Count == 0)
        {
            Fail($"Expected expectation {expectationId} to have answered {(times is null ? "at least once" : $"{times} time(s)")}, but it answered {matching.Count} time(s).{Describe(all)}");
        }

        return matching;
    }

    /// <summary>
    /// Fetches the received requests and asserts the expectation with <paramref name="expectationId"/> answered at
    /// least once, as <see cref="ShouldHaveBeenAnsweredBy"/>.
    /// </summary>
    /// <param name="client">The mock server client.</param>
    /// <param name="expectationId">The expectation's <c>id</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The requests it answered.</returns>
    public static async Task<IReadOnlyList<RecordedRequest>> AssertReceivedAsync(
        this MockServerClient client, string expectationId, CancellationToken cancellationToken = default) =>
        (await client.GetRequestsAsync(cancellationToken: cancellationToken)).ShouldHaveBeenAnsweredBy(expectationId);

    /// <summary>
    /// Fetches the received requests and asserts the expectation with <paramref name="expectationId"/> answered exactly
    /// <paramref name="times"/> times, as <see cref="ShouldHaveBeenAnsweredBy"/>.
    /// </summary>
    /// <param name="client">The mock server client.</param>
    /// <param name="expectationId">The expectation's <c>id</c>.</param>
    /// <param name="times">The exact number expected.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The requests it answered.</returns>
    public static async Task<IReadOnlyList<RecordedRequest>> AssertReceivedAsync(
        this MockServerClient client, string expectationId, int times, CancellationToken cancellationToken = default) =>
        (await client.GetRequestsAsync(cancellationToken: cancellationToken)).ShouldHaveBeenAnsweredBy(expectationId, times);

    /// <summary>Fetches the received requests and asserts as <see cref="ShouldHaveReceived"/>.</summary>
    /// <param name="client">The mock server client.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">An exact path, template or regular expression.</param>
    /// <param name="times">The exact number expected; at least one when <see langword="null"/>.</param>
    /// <param name="predicate">An extra condition.</param>
    /// <returns>The matching requests.</returns>
    public static async Task<IReadOnlyList<RecordedRequest>> AssertReceivedAsync(
        this MockServerClient client, string method, string path, int? times = null, Func<RecordedRequest, bool>? predicate = null) =>
        (await client.GetRequestsAsync()).ShouldHaveReceived(method, path, times, predicate);

    /// <summary>Fetches the received requests and asserts as <see cref="ShouldNotHaveReceived"/>.</summary>
    /// <param name="client">The mock server client.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">An exact path, template or regular expression.</param>
    /// <param name="predicate">An extra condition.</param>
    public static async Task AssertNotReceivedAsync(
        this MockServerClient client, string method, string path, Func<RecordedRequest, bool>? predicate = null) =>
        (await client.GetRequestsAsync()).ShouldNotHaveReceived(method, path, predicate);

    /// <summary>Deserializes the request body.</summary>
    /// <typeparam name="T">The body type.</typeparam>
    /// <param name="request">The request.</param>
    /// <returns>The body, or <see langword="default"/> when empty.</returns>
    public static T? BodyAs<T>(this RecordedRequest request) =>
        string.IsNullOrEmpty(request.Body) ? default : JsonSerializer.Deserialize<T>(request.Body, MockServerJson.Options);

    /// <summary>A header's first value, case-insensitive.</summary>
    /// <param name="request">The request.</param>
    /// <param name="name">The header name.</param>
    /// <returns>The value, or <see langword="null"/>.</returns>
    public static string? Header(this RecordedRequest request, string name) =>
        request.Headers.FirstOrDefault(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();

    private static List<RecordedRequest> Filter(List<RecordedRequest> requests, string method, string path, Func<RecordedRequest, bool>? predicate) =>
        requests.Where(r => string.Equals(r.Method, method, StringComparison.OrdinalIgnoreCase)
                            && ExpectationMatcher.MatchPath(path, r.Path) != ExpectationMatcher.PathMatch.None
                            && (predicate is null || predicate(r))).ToList();

    private static void Fail(string message) =>
        AssertionChain.GetOrCreate().FailWith(message.Replace("{", "{{").Replace("}", "}}"));

    private static string Describe(IReadOnlyCollection<RecordedRequest> requests)
    {
        if (requests.Count == 0)
        {
            return " No requests were received.";
        }

        var text = new StringBuilder("\nReceived:");
        foreach (var r in requests.TakeLast(20))
        {
            text.Append($"\n  #{r.Sequence} {r.Method} {r.Path}{r.QueryString} → {r.StatusCode} ({r.MatchedExpectation ?? "unmatched"})");
        }

        if (requests.Count > 20)
        {
            text.Append($"\n  … and {requests.Count - 20} earlier");
        }

        return text.ToString();
    }
}
