using Anarchy.Toolkit.Automation.Build.Extensions.Common;
using AwesomeAssertions;
using Fallout.Common;
using System.Runtime.CompilerServices;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Extensions.Common;

public class ConversionExtensionsTest
{
    [Fact]
    public void As_WhenBuildImplementsComponent_ReturnsTheSameInstance()
    {
        IFalloutBuild build = new ComponentBuild();

        build.As<ITestComponent>().Should().BeSameAs(build);
#pragma warning disable CS0618 // Exercise the old source and binary entry point.
        Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Common.ConversionExtensions.As<ITestComponent>(build)
            .Should().BeSameAs(build);
#pragma warning restore CS0618
    }

    [Fact]
    public void As_WhenBuildDoesNotImplementComponent_ThrowsInvalidCastException()
    {
        IFalloutBuild build = new PlainBuild();

        Action current = () => build.As<ITestComponent>();
#pragma warning disable CS0618 // Exercise the compatibility forwarder.
        Action legacy = () => Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Common.ConversionExtensions.As<ITestComponent>(build);
#pragma warning restore CS0618

        current.Should().Throw<InvalidCastException>();
        legacy.Should().Throw<InvalidCastException>();
    }

    [Fact]
    public void LegacyType_PreservesTheExtensionSignatureAndIsObsolete()
    {
        var legacy = typeof(ConversionExtensions).Assembly.GetType("Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Common.ConversionExtensions");

        legacy.Should().NotBeNull();
        legacy!.IsDefined(typeof(ObsoleteAttribute), false).Should().BeTrue();
        var method = legacy.GetMethod("As")!;
        method.IsDefined(typeof(ExtensionAttribute), false).Should().BeTrue();
        method.GetParameters().Select(parameter => parameter.ParameterType).Should().Equal(typeof(IFalloutBuild));
        method.MakeGenericMethod(typeof(ITestComponent)).ReturnType.Should().Be(typeof(ITestComponent));
    }

    // Plain classes rather than mocks: dynamic proxies of build interfaces break Fallout's type scan in other tests.
    private interface ITestComponent : IFalloutBuild;

    private sealed class ComponentBuild : FalloutBuild, ITestComponent;

    private sealed class PlainBuild : FalloutBuild;
}
