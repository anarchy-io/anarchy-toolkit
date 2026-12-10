using Anarchy.Toolkit.Testing.Automation;
using Anarchy.Toolkit.Testing.Automation.Helpers;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Automation.Helpers;

public sealed class FreePortsTest
{
    [Fact]
    public void ReplacePorts_ReplacesTheInsecureAndSecurePorts()
    {
        FreePorts.ReplacePorts("new LocalPorts(5000, PortSecure = 5001)", 6000, 6001).Should().Be("new LocalPorts(6000, PortSecure = 6001)");
    }

    [Fact]
    public void ReplacePorts_FailsWithoutPorts()
    {
        var replace = () => FreePorts.ReplacePorts("no ports", 1, 2);

        replace.Should().Throw<PresetVerificationException>();
    }

    [Fact]
    public void LambdaRunnerProject_ReferencesTheLambdaAndTheTestKitWithCentralVersions()
    {
        var project = LambdaRunner.Project("/s/Payments.csproj", LambdaRunner.DefaultTestKitReference);

        project.Should().Contain("<ProjectReference Include=\"/s/Payments.csproj\" />")
            .And.Contain(LambdaRunner.DefaultTestKitReference)
            .And.NotContain("ManagePackageVersionsCentrally");
        LambdaRunner.Program("Acme.Payments", "/health").Should().Contain("using Acme.Payments;").And.Contain("\"/health\"");
    }
}
