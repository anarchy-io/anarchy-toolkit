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
    public async Task RunAsync_NormalizesRelativeRootForCliHostsAndRunnerAndPreservesTheFolder()
    {
        var relative = $"verification-{Guid.NewGuid():N}";
        var root = Path.GetFullPath(relative);
        var options = new PresetVerificationOptions
        {
            Preset = "Acme.Preset",
            Root = relative,
            Cli = async (directory, arguments, token) => {
                directory.Should().Be(root);
                if (arguments[0] == "bootstrap")
                {
                    arguments[3].Should().Be(root);
                    return;
                }

                var name = arguments[2];
                var project = Directory.CreateDirectory(Path.Combine(directory, "src", name));
                await File.WriteAllTextAsync(Path.Combine(project.FullName, name + ".csproj"), "<Project />", token);
                if (arguments.Contains("--lambda-api"))
                {
                    await File.WriteAllTextAsync(Path.Combine(project.FullName, "EntryPointLambda.cs"),
                        "namespace Acme; public class EntryPointLambda { }", token);
                }
            },
            AfterScaffold = async (context, token) => {
                context.Root.Should().Be(root);
                context.BuildProject.Should().Be(Path.Combine(root, "build", "_build.csproj"));
                context.LambdaRunnerProject.Should().Be(Path.Combine(root, "runner", "Runner.csproj"));
                var lambda = Path.Combine(root, "src", "Payments", "Payments.csproj");
                context.Hosts[PresetHostKind.LambdaApi].Should().Be(lambda);
                var runner = await File.ReadAllTextAsync(context.LambdaRunnerProject, token);
                runner.Should().Contain($"<ProjectReference Include=\"{lambda}\" />");
                throw new PresetVerificationException("stop before build");
            }
        };

        try
        {
            var run = () => PresetVerificationRun.RunAsync(options, TestContext.Current.CancellationToken);
            (await run.Should().ThrowAsync<PresetVerificationException>()).WithMessage("stop before build");
            Directory.Exists(root).Should().BeTrue();
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RunAsync_DeletesItsTemporaryRootOnFailure()
    {
        string? root = null;
        var options = new PresetVerificationOptions
        {
            Preset = "Acme.Preset",
            Cli = (directory, _, _) => {
                root = directory;
                Directory.Exists(directory).Should().BeTrue();
                throw new PresetVerificationException("stop");
            }
        };

        var run = () => PresetVerificationRun.RunAsync(options, TestContext.Current.CancellationToken);
        (await run.Should().ThrowAsync<PresetVerificationException>()).WithMessage("stop");
        root.Should().NotBeNull();
        Directory.Exists(root).Should().BeFalse();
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
    public async Task LaunchOnFreePortAsync_MovesATakenPortBeforeLaunching()
    {
        var launched = new List<int>();

        var result = await PresetVerificationRun.LaunchOnFreePortAsync(1, port => {
            launched.Add(port);
            return Task.FromResult(port);
        }, () => Task.FromResult(2), port => port != 1);

        result.Should().Be(2);
        launched.Should().Equal(2);
    }

    [Fact]
    public async Task LaunchOnFreePortAsync_RelaunchesAHostThatCouldNotBind()
    {
        var launched = new List<int>();

        var result = await PresetVerificationRun.LaunchOnFreePortAsync(1, port => {
            launched.Add(port);
            return port == 1
                ? throw new PresetVerificationException("Failed to bind to address http://127.0.0.1:1: address already in use.")
                : Task.FromResult(port);
        }, () => Task.FromResult(2), _ => true);

        result.Should().Be(2);
        launched.Should().Equal(1, 2);
    }

    [Theory]
    [InlineData("Address already in use", 3)]
    [InlineData("answered 503", 1)]
    public async Task LaunchOnFreePortAsync_BoundsRetriesAndKeepsOtherFailures(string message, int expectedLaunches)
    {
        var launches = 0;

        var launch = () => PresetVerificationRun.LaunchOnFreePortAsync<int>(1, _ => {
            launches++;
            throw new PresetVerificationException(message);
        }, () => Task.FromResult(2), _ => true);

        (await launch.Should().ThrowAsync<PresetVerificationException>()).WithMessage(message);
        launches.Should().Be(expectedLaunches);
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
