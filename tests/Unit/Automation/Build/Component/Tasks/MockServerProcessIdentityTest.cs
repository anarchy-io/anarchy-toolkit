using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using AwesomeAssertions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Component.Tasks;

public class MockServerProcessIdentityTest
{
    private const string FieldsUpToStartTicks = "S 1 42 42 0 -1 4194560 100 0 0 0 10 5 0 0 20 0 12 0 987654";

    [Theory]
    [InlineData("42 (dotnet) " + FieldsUpToStartTicks + " 1000 200\n", 987654UL)]
    [InlineData("42 (mock (web) server) 7) " + FieldsUpToStartTicks + " 1000 200\n", 987654UL)]
    [InlineData("42 (dotnet) " + FieldsUpToStartTicks, 987654UL)]
    [InlineData("42 (dotnet) S 1 42", null)]
    [InlineData("42 (dotnet) S 1 42 42 0 -1 4194560 100 0 0 0 10 5 0 0 20 0 12 0 unknown", null)]
    [InlineData("42 dotnet", null)]
    [InlineData("", null)]
    public void ParseLinuxStartTicks_ReadsTheStartTimeAfterTheCommandName(string stat, ulong? expected) =>
        MockServerProcessIdentity.ParseLinuxStartTicks(stat).Should().Be(expected);

    [Fact]
    public void TryCapture_UsesOnlyTheValuesThatAreStableOnThePlatform()
    {
        using var process = Process.GetCurrentProcess();

        var identity = MockServerProcessIdentity.TryCapture(process);

        identity.Should().NotBeNull();
        if (OperatingSystem.IsLinux())
        {
            identity!.StartUtcTicks.Should().BeNull("the derived start time differs between processes");
            identity.LinuxStartTicks.Should().BePositive();
            Guid.TryParse(identity.LinuxBootId, out _).Should().BeTrue();
        }
        else
        {
            identity.Should().Be(new MockServerProcessIdentity(process.StartTime.ToUniversalTime().Ticks, null, null));
        }
    }
}
