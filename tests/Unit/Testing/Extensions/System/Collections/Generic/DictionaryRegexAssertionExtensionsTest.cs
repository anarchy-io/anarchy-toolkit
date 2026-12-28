using Anarchy.Toolkit.Testing.Extensions.System.Collections.Generic;
using AwesomeAssertions;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Extensions.System.Collections.Generic;

public sealed partial class DictionaryRegexAssertionExtensionsTest
{
    private static Dictionary<string, object?> Items(params object?[] values) => new() { ["items"] = values };

    [GeneratedRegex("^[ab]$")]
    private static partial Regex AOrB();

    [GeneratedRegex("^[bc]$")]
    private static partial Regex BOrC();

    [Fact]
    public void ShouldContainDictionaryWithRegex_ReassignsOverlappingPatternsForALiteral()
    {
        Items("a", "b", "c", "extra").ShouldContainDictionaryWithRegex(Items(AOrB(), BOrC(), "a"));
    }

    [Fact]
    public void ShouldContainDictionaryWithRegex_MatchesNestedSequencesWithDuplicates()
    {
        Items(Items("a", "b", "a")).ShouldContainDictionaryWithRegex(Items(Items(AOrB(), "a", "a")));
    }

    [Fact]
    public void ShouldContainDictionaryWithRegex_ReportsMissingDuplicateWithoutReusingAnItem()
    {
        var compare = () => Items("a", "b", "c").ShouldContainDictionaryWithRegex(Items(AOrB(), "a", "a"));

        compare.Should().Throw<Exception>().WithMessage("*Missing matching sequence item*$.items*[2]*");
    }

    [Fact]
    public void ShouldContainDictionaryWithRegex_ReportsInsufficientCardinality()
    {
        var compare = () => Items("a").ShouldContainDictionaryWithRegex(Items("a", "a"));

        compare.Should().Throw<Exception>().WithMessage("*Sequence length mismatch*$.items*expected at least 2*");
    }
}
