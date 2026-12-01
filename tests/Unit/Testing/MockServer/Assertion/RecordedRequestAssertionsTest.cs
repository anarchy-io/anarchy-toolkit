using Anarchy.Toolkit.Runtime.Web.MockServer.Entity;
using Anarchy.Toolkit.Testing.MockServer.Assertion;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.MockServer.Assertion;

public class RecordedRequestAssertionsTest
{
    [Fact]
    public void ShouldAllHaveBeenMatched_FailsOnMissesAndMatchAllAnswers()
    {
        var matched = new[] {
            new RecordedRequest { Path = "/valid", MatchedExpectation = "valid", WasUnmatched = false },
            new RecordedRequest { Path = "/legacy", MatchedExpectation = "legacy middleware" },
        };
        matched.ShouldAllHaveBeenMatched();

        Action unmatched = () => new[] {
            new RecordedRequest { Path = "/miss", WasUnmatched = true },
        }.ShouldAllHaveBeenMatched();
        unmatched.Should().Throw<Exception>().WithMessage("*miss*");

        Action matchAll = () => new[] {
            new RecordedRequest { Path = "/caught", MatchedExpectation = "fallback (* *)", MatchedMatchAll = true, WasUnmatched = false },
        }.ShouldAllHaveBeenMatched();
        matchAll.Should().Throw<Exception>().WithMessage("*caught*");
    }

    [Fact]
    public void ShouldHaveNoUnmatchedRequests_FailsOnMissesAndMatchAllAnswersAndSupportsOlderRecords()
    {
        var matched = new[] {
            new RecordedRequest { Path = "/valid", MatchedExpectation = "valid", MatchedExpectationId = "valid", WasUnmatched = false },
            new RecordedRequest { Path = "/legacy", MatchedExpectation = "legacy middleware" },
        };
        matched.ShouldHaveNoUnmatchedRequests();

        Action matchAll = () => new[] {
            new RecordedRequest { Path = "/caught", MatchedExpectation = "fallback (* *)", MatchedExpectationId = "fallback", MatchedMatchAll = true, WasUnmatched = false },
        }.ShouldHaveNoUnmatchedRequests();
        matchAll.Should().Throw<Exception>().WithMessage("*caught*");
        Action oldUnmatched = () => new[] { new RecordedRequest { Path = "/old-unmatched" } }.ShouldHaveNoUnmatchedRequests();
        oldUnmatched.Should().Throw<Exception>().WithMessage("*old-unmatched*");
    }

    [Fact]
    public void ShouldHaveBeenAnsweredBy_CountsRequestsByExpectationId()
    {
        var records = new[] {
            new RecordedRequest { Path = "/a", MatchedExpectationId = "orders" },
            new RecordedRequest { Path = "/b", MatchedExpectationId = "orders" },
            new RecordedRequest { Path = "/c", MatchedExpectationId = "other" },
        };

        records.ShouldHaveBeenAnsweredBy("orders", 2).Select(r => r.Path).Should().Equal("/a", "/b");
        records.ShouldHaveBeenAnsweredBy("other");
        Action missing = () => records.ShouldHaveBeenAnsweredBy("absent");
        missing.Should().Throw<Exception>().WithMessage("*absent*at least once*0 time(s)*");
    }

    [Fact]
    public void IsMatchAll_IsTrueOnlyForAnEmptyMatcher()
    {
        new MockRequestMatcher().IsMatchAll.Should().BeTrue();
        new MockRequestMatcher { Method = "GET" }.IsMatchAll.Should().BeFalse();
        new MockRequestMatcher { Path = "/x" }.IsMatchAll.Should().BeFalse();
        new MockRequestMatcher { Headers = [] }.IsMatchAll.Should().BeTrue();
    }
}
