using Anarchy.Toolkit.Runtime.Web.Helpers.Cli.Exceptions;
using Anarchy.Toolkit.Runtime.Web.Helpers.Cli.ProcessRunners;
using AwesomeAssertions;
using System.Runtime.InteropServices;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Helpers.Cli.ProcessRunners;

public class PlatformInfoRunnerTest
{
    [Fact]
    public async Task GetHostCpuArchitectureAsync_OnWindows_UsesOperatingSystemArchitecture()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var expected = RuntimeInformation.OSArchitecture switch
        {
            Architecture.X64 => "x86_64",
            Architecture.Arm64 => "arm64",
            var other => other.ToString().ToLowerInvariant(),
        };

        var architecture = await PlatformInfoRunner.GetHostCpuArchitectureAsync(TestContext.Current.CancellationToken);

        architecture.Should().Be(expected);
        (await PlatformInfoRunner.IsArmHostAsync(TestContext.Current.CancellationToken)).Should().Be(expected == "arm64");
    }

    [Theory]
    [InlineData("arm64", true)]
    [InlineData("aarch64", true)]
    [InlineData("x86_64", false)]
    [InlineData("armv7l", false)]
    [InlineData("", false)]
    public void IsArm64Architecture_RecognizesArm64Aliases(string architecture, bool expected) =>
        PlatformInfoRunner.IsArm64Architecture(architecture).Should().Be(expected);

    [Fact]
    public async Task GetUnixHostCpuArchitectureAsync_WhenCommandCannotStart_ReturnsEmptyString()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var architecture = await PlatformInfoRunner.GetUnixHostCpuArchitectureAsync(
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")),
            TestContext.Current.CancellationToken);

        architecture.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnixHostCpuArchitectureAsync_WhenCanceled_PropagatesCancellation()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var missingCommand = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        var action = () => PlatformInfoRunner.GetUnixHostCpuArchitectureAsync(
            missingCommand,
            cancellationSource.Token);

        await action.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task GetUnixHostCpuArchitectureAsync_WhenCommandExitsWithError_PropagatesFailure()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var action = () => PlatformInfoRunner.GetUnixHostCpuArchitectureAsync(
            "/usr/bin/false",
            TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<ProcessExitCodeException>();
    }
}
