using Anarchy.Toolkit.Testing.Core.Health.Fake;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Core.Health.Fake;

public sealed class BuildMetadataFakeTest
{
    [Fact]
    public void Constructor_WithDefaults_ProvidesGenericTestMetadata()
    {
        var result = new BuildMetadataFake();

        result.ApplicationName.Should().Be("test-application");
        result.ApplicationVersion.Should().Be("1.0.0-test");
        result.TargetFramework.Should().BeNull();
        result.BuildNumber.Should().BeNull();
        result.BuildMachineName.Should().BeNull();
        result.BuildUsername.Should().BeNull();
        result.BuildTimestamp.Should().BeNull();
        result.BuildCommitHash.Should().BeNull();
        result.RunbookUri.Should().BeNull();
    }

    [Fact]
    public void Constructor_WithScenarioValues_UsesThem()
    {
        var timestamp = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

        var result = new BuildMetadataFake(
            "orders",
            "2.3.4",
            "net10.0",
            "build-42",
            "builder-1",
            "ci-user",
            timestamp,
            "abc123",
            "https://example.test/runbook");

        result.ApplicationName.Should().Be("orders");
        result.ApplicationVersion.Should().Be("2.3.4");
        result.TargetFramework.Should().Be("net10.0");
        result.BuildNumber.Should().Be("build-42");
        result.BuildMachineName.Should().Be("builder-1");
        result.BuildUsername.Should().Be("ci-user");
        result.BuildTimestamp.Should().Be(timestamp);
        result.BuildCommitHash.Should().Be("abc123");
        result.RunbookUri.Should().Be("https://example.test/runbook");
    }
}
