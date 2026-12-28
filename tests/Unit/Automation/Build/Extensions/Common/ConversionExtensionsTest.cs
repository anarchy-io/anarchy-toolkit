using Anarchy.Toolkit.Automation.Build.Extensions.Common;
using AwesomeAssertions;
using Fallout.Common;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Extensions.Common;

public class ConversionExtensionsTest
{
    [Fact]
    public void As_WhenBuildImplementsComponent_ReturnsTheSameInstance()
    {
        IFalloutBuild build = new ComponentBuild();

        build.As<ITestComponent>().Should().BeSameAs(build);
    }

    [Fact]
    public void As_WhenBuildDoesNotImplementComponent_ThrowsInvalidCastException()
    {
        IFalloutBuild build = new PlainBuild();

        Action act = () => build.As<ITestComponent>();

        act.Should().Throw<InvalidCastException>();
    }

    // Plain classes rather than mocks: dynamic proxies of build interfaces break Fallout's type scan in other tests.
    private interface ITestComponent : IFalloutBuild;

    private sealed class ComponentBuild : FalloutBuild, ITestComponent;

    private sealed class PlainBuild : FalloutBuild;
}
