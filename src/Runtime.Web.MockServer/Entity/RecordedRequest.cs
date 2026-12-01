using System.Text.Json.Serialization;

namespace Anarchy.Toolkit.Runtime.Web.MockServer.Entity;

/// <summary>
/// A request the mock server received, with how it was answered. Written as one JSON line to the record file and
/// returned by <c>GET /__mock/requests</c>.
/// </summary>
public sealed class RecordedRequest
{
    /// <summary>A sequence number, starting at 1 for each server run.</summary>
    public long Sequence { get; set; }

    /// <summary>When it was received.</summary>
    public DateTimeOffset Timestamp { get; set; }

    /// <summary>The HTTP method.</summary>
    public string Method { get; set; } = "";

    /// <summary>The path, without the query string.</summary>
    public string Path { get; set; } = "";

    /// <summary>The query string, including the leading <c>?</c>, or empty.</summary>
    public string QueryString { get; set; } = "";

    /// <summary>The query parameters.</summary>
    public Dictionary<string, string[]> Query { get; set; } = [];

    /// <summary>The request headers.</summary>
    public Dictionary<string, string[]> Headers { get; set; } = [];

    /// <summary>The request body as text, or <see langword="null"/> when empty.</summary>
    public string? Body { get; set; }

    /// <summary>The display name of the expectation or label of the middleware that answered, or <see langword="null"/> when unanswered.</summary>
    public string? MatchedExpectation { get; set; }

    /// <summary>The ID of the expectation that actually answered (after any middleware replaced it), if it has one.</summary>
    public string? MatchedExpectationId { get; set; }

    /// <summary>Whether the expectation that answered has an empty matcher and so matches every request.</summary>
    public bool MatchedMatchAll { get; set; }

    /// <summary>Whether the server answered with its no-match response or no responder was labelled; null in older recordings.</summary>
    public bool? WasUnmatched { get; set; }

    /// <summary>
    /// Whether the request counts as unmatched: no expectation matched it, or only a match-all expectation answered it.
    /// </summary>
    [JsonIgnore]
    public bool IsUnmatched => (WasUnmatched ?? MatchedExpectation is null) || MatchedMatchAll;

    /// <summary>The response status code.</summary>
    public int StatusCode { get; set; }

    /// <summary>How long it took to answer, in milliseconds.</summary>
    public double DurationMs { get; set; }
}
