using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using AwesomeAssertions;
using Fallout.Common.IO;
using System.Diagnostics;
using System.Text.Json;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Component.Tasks;

public class MockServerTasksTest
{
    [Fact]
    public void Arguments_IncludesOnlyGivenOptions()
    {
        MockServerTasks.Arguments(7000, ["a.json", "mocks"], "out.jsonl", "detailed", "--watch  --unmatched-status 500")
            .Should()
            .Equal("--port", "7000", "--expectations", "a.json", "--expectations", "mocks", "--record", "out.jsonl",
                "--verbosity", "detailed", "--watch", "--unmatched-status", "500");

        MockServerTasks.Arguments(null, [], null, null, null)
            .Should()
            .BeEmpty();
    }

    [Fact]
    public void Arguments_WithoutUi_PassesNoUi()
    {
        MockServerTasks.Arguments(null, [], null, null, null, ui: false)
            .Should()
            .Equal("--no-ui");
    }

    [Theory]
    [InlineData("MOCKSERVER_READY port=6001 url=http://localhost:6001", 6001, "http://localhost:6001")]
    [InlineData("something else", null, null)]
    public void ParseReady_ReadsPortAndUrl(string line, int? port, string? url) =>
        MockServerTasks.ParseReady(line)
            .Should()
            .Be(port is null ? null : (port.Value, url!));

    [Fact]
    public void BuildDotNetRunCommand_PreservesArgumentBoundaries()
    {
        var project = AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "mock server", "Runtime.Web.MockServer.csproj"));
        const string extra = "value with spaces & ^ | \" '";

        MockServerDetachedLaunch.BuildDotNetRunCommand(project, "Release", ["--extra", extra])
            .Should()
            .Equal("dotnet", "run", "--project", project.ToString(), "--configuration", "Release", "--no-build",
                "--no-launch-profile", "--", "--extra", extra);
    }

    [Fact]
    public void BuildUnixPlan_UsesFixedScriptAndPositionalArguments()
    {
        var project = AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "mock server", "Runtime.Web.MockServer.csproj"));
        var logFile = AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "mock-server.log"));
        const string extra = "value with spaces & | $ \" '";

        var command = MockServerDetachedLaunch.BuildDotNetRunCommand(project, "Release", ["--extra", extra]);
        var start = MockServerDetachedLaunch.BuildUnixStartInfo(AbsolutePath.Create(Path.GetTempPath()), logFile, command);

        start.FileName.Should().Be("/bin/sh");
        start.ArgumentList[0].Should().Be("-c");
        start.ArgumentList[1].Should().Contain("exec \"$@\"");
        start.ArgumentList[1].Should().NotContain(extra);
        start.ArgumentList.Should().Contain(extra);
    }

    [Fact]
    public void Read_WhenTheIdentityMatches_ReturnsTheState()
    {
        using var process = Process.GetCurrentProcess();

        ReadSavedState(process, MockServerProcessIdentity.TryCapture(process)!)
            .Should()
            .Be((new MockServerState(process.Id, 6001, "http://localhost:6001", "server.log"), true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_WhenTheIdentityDiffersByOneTick_RetiresTheState(bool later)
    {
        using var process = Process.GetCurrentProcess();
        var identity = MockServerProcessIdentity.TryCapture(process)!;
        var changed = later
            ? identity with { StartUtcTicks = identity.StartUtcTicks + 1, LinuxStartTicks = identity.LinuxStartTicks + 1 }
            : identity with { StartUtcTicks = identity.StartUtcTicks - 1, LinuxStartTicks = identity.LinuxStartTicks - 1 };

        ReadSavedState(process, changed)
            .Should()
            .Be(((MockServerState?)null, false));
    }

    [Fact]
    public void Read_WhenTheBootDiffers_RetiresTheState()
    {
        using var process = Process.GetCurrentProcess();
        var identity = MockServerProcessIdentity.TryCapture(process)!;

        ReadSavedState(process, identity with { LinuxBootId = Guid.NewGuid().ToString() })
            .Should()
            .Be(((MockServerState?)null, false));
    }

    [Fact]
    public void Read_WhenTheStateHasNoIdentity_RetiresTheState()
    {
        using var process = Process.GetCurrentProcess();

        ReadSavedState(process, new MockServerProcessIdentity(null, null, null))
            .Should()
            .Be(((MockServerState?)null, false));
    }

    [Fact]
    public void Read_OnLinuxWithOnlyADerivedStartTime_RetiresTheState()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Other platforms identify the process by its start time.");
        using var process = Process.GetCurrentProcess();

        ReadSavedState(process, new MockServerProcessIdentity(process.StartTime.ToUniversalTime().Ticks, null, null))
            .Should()
            .Be(((MockServerState?)null, false));
    }

    private static (MockServerState? State, bool StateFileKept) ReadSavedState(Process process, MockServerProcessIdentity identity)
    {
        var temp = Directory.CreateTempSubdirectory("anarchy-mock-server-state-").FullName;
        try
        {
            var stateFile = AbsolutePath.Create(temp) / "state.json";
            File.WriteAllText(stateFile, JsonSerializer.Serialize(new {
                ProcessId = process.Id,
                Port = 6001,
                Url = "http://localhost:6001",
                LogFile = "server.log",
                ProcessStartUtcTicks = identity.StartUtcTicks,
                identity.LinuxStartTicks,
                identity.LinuxBootId,
                ExecutablePath = process.MainModule!.FileName
            }));

            return (MockServerTasks.Read(stateFile), File.Exists(stateFile));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }
}
