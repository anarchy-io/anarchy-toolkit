using Anarchy.Toolkit.Testing.Helpers.Tests;
using AwesomeAssertions;
using System.Numerics;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Helpers.Tests;

public class TestHelperRandomNumberTest
{
    [Fact]
    public void RandomNumber_ReturnsVariedValuesWithinIntegralAndFractionalBounds()
    {
        var integers = Enumerable.Range(0, 64).Select(_ => TestHelper.RandomNumber(100)).ToArray();
        var fractions = Enumerable.Range(0, 64).Select(_ => TestHelper.RandomNumber(0.25)).ToArray();
        var halfBound = (Half)0.25;
        var halves = Enumerable.Range(0, 64).Select(_ => TestHelper.RandomNumber(halfBound)).ToArray();

        integers.Should().OnlyContain(value => value >= 0 && value < 100).And.Contain(value => value > 0);
        fractions.Should().OnlyContain(value => value >= 0 && value < 0.25).And.Contain(value => value > 0);
        halves.Should().OnlyContain(value => value >= (Half)0 && value < halfBound).And.Contain(value => value > (Half)0);
    }

    [Fact]
    public void RandomNumber_SupportsWideAndSmallBounds()
    {
        var wideBound = BigInteger.One << 2048;
        var wide = TestHelper.RandomNumber(wideBound);

        (wide >= BigInteger.Zero && wide < wideBound).Should().BeTrue();
        (TestHelper.RandomNumber(UInt128.MaxValue) < UInt128.MaxValue).Should().BeTrue();
        TestHelper.RandomNumber(0).Should().Be(0);
        TestHelper.RandomNumber(1).Should().Be(0);
        TestHelper.RandomNumber(Half.Epsilon).Should().Be((Half)0);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RandomNumber_ReturnsZeroForNegativeAndNonFiniteBounds(double max)
    {
        TestHelper.RandomNumber(max).Should().Be(0);
    }
}
