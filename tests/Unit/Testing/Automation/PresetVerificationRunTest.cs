using Anarchy.Toolkit.Testing.Automation;
using AwesomeAssertions;
using System.Text.Json;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Automation;

public sealed class PresetVerificationRunTest
{
    private static PresetVerificationOptions Options(Action<PresetHostKind, JsonElement>? verifyHost = null) => new()
    {
        Preset = "Acme.Preset@1.2.0",
        SolutionName = "Orders",
        BootstrapArguments = ["--layout", "single-app"],
        ScaffoldArguments = ["--no-swagger"],
        ExpectedParameterStorePaths = ["/a", "/b"],
        VerifyHost = verifyHost
    };

    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    [Fact]
    public void BootstrapArguments_PassThePresetTheSolutionAndTheExtraArguments()
    {
        PresetVerificationRun.BootstrapArguments(Options(), "/root").Should().Equal(
            "bootstrap", "Orders", "--output", "/root", "--no-tests", "--preset", "Acme.Preset@1.2.0", "--layout", "single-app");
    }

    [Fact]
    public void ScaffoldArguments_ScaffoldAContainerApiALambdaApiAndAContainerJob()
    {
        var arguments = PresetVerificationRun.ScaffoldArguments(Options());

        arguments.Should().HaveCount(3);
        arguments[0].Should().Equal("scaffold", "api", "Orders", "--container", "--no-swagger");
        arguments[1].Should().Equal("scaffold", "api", "Payments", "--lambda-api", "--no-swagger");
        arguments[2].Should().Equal("scaffold", "job", "Reports", "--container", "--no-swagger");
    }

    [Fact]
    public void HostEnvironment_PointsAtTheFakeEndpointAndKeepsGivenCredentials()
    {
        var options = new PresetVerificationOptions
        {
            Preset = "p",
            Environment = new Dictionary<string, string> { ["AWS_REGION"] = "us-east-1", ["AWS_ENDPOINT_URL_SSM"] = "ignored" }
        };

        var environment = PresetVerificationRun.HostEnvironment(options, "http://localhost:1/");

        environment["AWS_ENDPOINT_URL_SSM"].Should().Be("http://localhost:1/");
        environment["AWS_REGION"].Should().Be("us-east-1");
        environment["AWS_ACCESS_KEY_ID"].Should().Be("test");
    }

    [Theory]
    [InlineData(new[] { "/b", "/a", "/a" }, true)]
    [InlineData(new[] { "/a" }, false)]
    [InlineData(new[] { "/a", "/b", "/c" }, false)]
    public void PathsMatch_IgnoresOrderAndRepeats(string[] recorded, bool expected)
    {
        PresetVerificationRun.PathsMatch(["/a", "/b"], recorded).Should().Be(expected);
    }

    [Fact]
    public void Verify_CallsTheHostCallbackForEveryHealthyHost()
    {
        var verified = new List<(PresetHostKind Kind, string? Writer)>();
        var health = new Dictionary<PresetHostKind, JsonElement>
        {
            [PresetHostKind.ContainerApi] = Json("""{"status":"healthy","writer":"api"}"""),
            [PresetHostKind.LambdaApi] = Json("""{"status":"healthy","writer":"lambda"}""")
        };

        PresetVerificationRun.Verify(Options((kind, body) => verified.Add((kind, body.GetProperty("writer").GetString()))), health, ["/a", "/b"]);

        verified.Should().Equal((PresetHostKind.ContainerApi, "api"), (PresetHostKind.LambdaApi, "lambda"));
    }

    [Fact]
    public void Verify_FailsAnUnhealthyHostBeforeItsCallback()
    {
        var called = false;
        var health = new Dictionary<PresetHostKind, JsonElement> { [PresetHostKind.ContainerJob] = Json("""{"status":"unhealthy"}""") };

        var verify = () => PresetVerificationRun.Verify(Options((_, _) => called = true), health, ["/a", "/b"]);

        verify.Should().Throw<PresetVerificationException>().WithMessage("*ContainerJob*");
        called.Should().BeFalse();
    }

    [Fact]
    public void Verify_FailsWhenTheRequestedPathsDiffer()
    {
        var verify = () => PresetVerificationRun.Verify(Options(), new Dictionary<PresetHostKind, JsonElement>(), ["/a"]);

        verify.Should().Throw<PresetVerificationException>().WithMessage("*/a, /b*");
    }

    [Fact]
    public async Task RunAsync_CreatesAMissingRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-verification-" + Guid.NewGuid().ToString("N"));
        var failing = new PresetVerificationOptions
        {
            Preset = "Acme.Preset",
            Root = root,
            Cli = (_, _, _) => throw new PresetVerificationException("stop")
        };

        try
        {
            var run = () => PresetVerificationRun.RunAsync(failing, TestContext.Current.CancellationToken);
            await run.Should().ThrowAsync<PresetVerificationException>();
            Directory.Exists(root).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Verify_PassesEveryAdditionalHealthBodyToVerifyHost()
    {
        var verified = new List<string?>();
        var health = new Dictionary<PresetHostKind, JsonElement> { [PresetHostKind.ContainerApi] = Json("""{ "status": "healthy", "writer": "main" }""") };
        var additional = new Dictionary<PresetHostKind, IReadOnlyDictionary<string, JsonElement>>
        {
            [PresetHostKind.ContainerApi] = new Dictionary<string, JsonElement> { ["/health/other"] = Json("""{ "writer": "extra" }""") }
        };

        PresetVerificationRun.Verify(Options((_, body) => verified.Add(body.GetProperty("writer").GetString())), health, ["/a", "/b"], additional);

        verified.Should().Equal("main", "extra");
    }

    [Fact]
    public void ContainerEnvironment_AddsThePort_WithoutChangingTheSource()
    {
        var source = new Dictionary<string, string> { ["A"] = "1" };

        var environment = PresetVerificationRun.ContainerEnvironment(source, 5123);

        environment.Should().Contain("PORT", "5123").And.Contain("A", "1");
        source.Should().NotContainKey("PORT");
    }
}
