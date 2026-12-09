using Anarchy.Toolkit.Testing.Automation;
using AwesomeAssertions;
using System.Text.Json;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Automation;

public sealed class PresetAcceptanceRunTest
{
    private static PresetAcceptanceOptions Options(Action<AcceptanceHostKind, JsonElement>? verifyHost = null) => new()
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
        PresetAcceptanceRun.BootstrapArguments(Options(), "/root").Should().Equal(
            "bootstrap", "Orders", "--output", "/root", "--no-tests", "--preset", "Acme.Preset@1.2.0", "--layout", "single-app");
    }

    [Fact]
    public void ScaffoldArguments_ScaffoldAContainerApiALambdaApiAndAContainerJob()
    {
        var arguments = PresetAcceptanceRun.ScaffoldArguments(Options());

        arguments.Should().HaveCount(3);
        arguments[0].Should().Equal("scaffold", "api", "Orders", "--container", "--no-swagger");
        arguments[1].Should().Equal("scaffold", "api", "Payments", "--lambda-api", "--no-swagger");
        arguments[2].Should().Equal("scaffold", "job", "Reports", "--container", "--no-swagger");
    }

    [Fact]
    public void HostEnvironment_PointsAtTheFakeEndpointAndKeepsGivenCredentials()
    {
        var options = new PresetAcceptanceOptions
        {
            Preset = "p",
            Environment = new Dictionary<string, string> { ["AWS_REGION"] = "us-east-1", ["AWS_ENDPOINT_URL_SSM"] = "ignored" }
        };

        var environment = PresetAcceptanceRun.HostEnvironment(options, "http://localhost:1/");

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
        PresetAcceptanceRun.PathsMatch(["/a", "/b"], recorded).Should().Be(expected);
    }

    [Fact]
    public void Verify_CallsTheHostCallbackForEveryHealthyHost()
    {
        var verified = new List<(AcceptanceHostKind Kind, string? Writer)>();
        var health = new Dictionary<AcceptanceHostKind, JsonElement>
        {
            [AcceptanceHostKind.ContainerApi] = Json("""{"status":"healthy","writer":"api"}"""),
            [AcceptanceHostKind.LambdaApi] = Json("""{"status":"healthy","writer":"lambda"}""")
        };

        PresetAcceptanceRun.Verify(Options((kind, body) => verified.Add((kind, body.GetProperty("writer").GetString()))), health, ["/a", "/b"]);

        verified.Should().Equal((AcceptanceHostKind.ContainerApi, "api"), (AcceptanceHostKind.LambdaApi, "lambda"));
    }

    [Fact]
    public void Verify_FailsAnUnhealthyHostBeforeItsCallback()
    {
        var called = false;
        var health = new Dictionary<AcceptanceHostKind, JsonElement> { [AcceptanceHostKind.ContainerJob] = Json("""{"status":"unhealthy"}""") };

        var verify = () => PresetAcceptanceRun.Verify(Options((_, _) => called = true), health, ["/a", "/b"]);

        verify.Should().Throw<PresetAcceptanceException>().WithMessage("*ContainerJob*");
        called.Should().BeFalse();
    }

    [Fact]
    public void Verify_FailsWhenTheRequestedPathsDiffer()
    {
        var verify = () => PresetAcceptanceRun.Verify(Options(), new Dictionary<AcceptanceHostKind, JsonElement>(), ["/a"]);

        verify.Should().Throw<PresetAcceptanceException>().WithMessage("*/a, /b*");
    }
}
