using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;
using Fallout.Common.IO;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Component.Tasks;

public class MockServerTasksTest
{
    private const string StateFileVariable = "ANARCHY_TEST_MOCK_SERVER_STATE";
    private const string ResultFileVariable = "ANARCHY_TEST_MOCK_SERVER_RESULT";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

#if DEBUG
    private const string Configuration = "Debug";
#else
    private const string Configuration = "Release";
#endif

    [Fact]
    public async Task StartAndStop_RunTheMockServerInTheBackground()
    {
        var root = AbsolutePath.Create(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../..")));
        var project = root / "src" / "Runtime.Web.MockServer" / "Runtime.Web.MockServer.csproj";
        var temp = AbsolutePath.Create(Directory.CreateTempSubdirectory("mockserver tasks-")
            .FullName);
        var stateFile = temp / "state.json";
        var logFile = temp / "server.log";

        await File.WriteAllTextAsync(temp / "ping.json",
            """{ "httpRequest": { "path": "/ping" }, "httpResponse": { "body": "pong" } }""",
            TestContext.Current.CancellationToken);

        string? validState = null;

        try
        {
            var startArguments = MockServerTasks.Arguments(0, [temp / "ping.json"], null, "minimal", null);
            using var go = new ManualResetEventSlim(false);

            var first = Task.Run(() => TryStart(go, project, startArguments, temp, stateFile, logFile), Ct);
            var second = Task.Run(() => TryStart(go, project, startArguments, temp, stateFile, logFile), Ct);
            go.Set();

            var attempts = await Task.WhenAll(first, second);
            if (File.Exists(stateFile))
            {
                validState = await File.ReadAllTextAsync(stateFile, Ct);
            }
            attempts.Count(attempt => attempt.State is not null)
                .Should()
                .Be(1);
            attempts.Count(attempt => attempt.Error is InvalidOperationException)
                .Should()
                .Be(1);
            attempts.Single(attempt => attempt.Error is InvalidOperationException).Error!.Message
                .Should()
                .Contain("already running");

            var state = attempts.Single(attempt => attempt.State is not null).State!;

            MockServerTasks.Read(stateFile)
                .Should()
                .Be(state);

            using var http = new HttpClient
            {
                BaseAddress = new Uri(state.Url)
            };

            (await http.GetStringAsync("/ping", Ct)).Should()
                .Be("pong");

            (await http.GetFromJsonAsync<JsonElement>("/__mock/requests", Ct)).GetArrayLength()
                .Should()
                .Be(1);

            var starting = () => MockServerTasks.Start(project, Configuration, [], temp, stateFile, logFile,
                TimeSpan.FromSeconds(5));

            starting.Should()
                .Throw<InvalidOperationException>()
                .WithMessage("*already running*");

            var stale = JsonNode.Parse(validState!)!;
            var startTicks = OperatingSystem.IsLinux() ? "LinuxStartTicks" : "ProcessStartUtcTicks";
            stale[startTicks] = stale[startTicks]!.GetValue<long>() - 1;
            await File.WriteAllTextAsync(stateFile, stale.ToJsonString(), Ct);

            MockServerTasks.Stop(stateFile)
                .Should()
                .BeNull();

            (await http.GetStringAsync("/ping", Ct)).Should()
                .Be("pong");

            await File.WriteAllTextAsync(stateFile, JsonSerializer.Serialize(new MockServerState(state.ProcessId, state.Port, state.Url, state.LogFile)), Ct);

            MockServerTasks.Stop(stateFile)
                .Should()
                .BeNull();

            (await http.GetStringAsync("/ping", Ct)).Should()
                .Be("pong");

            await File.WriteAllTextAsync(stateFile, validState!, Ct);

            // Builds start and stop the server from different processes, so its identity must hold across them.
            var resultFile = temp / "other-process.json";
            var otherProcess = LocalProcessTasks.Run(temp, "dotnet",
                [
                    typeof(MockServerTasksTest).Assembly.Location, "-explicit", "only", "-method",
                    $"{typeof(MockServerTasksTest).FullName}.{nameof(OtherProcess_ReadsAndStopsTheMockServer)}"
                ],
                new Dictionary<string, string>
                {
                    [StateFileVariable] = stateFile,
                    [ResultFileVariable] = resultFile
                });

            otherProcess.ExitCode.Should()
                .Be(0, otherProcess.Output + otherProcess.Error);
            File.Exists(resultFile)
                .Should()
                .BeTrue(otherProcess.Output + otherProcess.Error);
            JsonSerializer.Deserialize<MockServerState?[]>(await File.ReadAllTextAsync(resultFile, Ct))
                .Should()
                .Equal(state, state);

            MockServerTasks.Read(stateFile)
                .Should()
                .BeNull();

            var afterStop = async () => await http.GetStringAsync("/ping", Ct);
            await afterStop.Should()
                .ThrowAsync<HttpRequestException>();
        }
        finally
        {
            if (validState is not null)
            {
                File.WriteAllText(stateFile, validState);
            }

            MockServerTasks.Stop(stateFile);
            Directory.Delete(temp, true);
        }

        static (MockServerState? State, Exception? Error) TryStart(
            ManualResetEventSlim gate,
            AbsolutePath projectPath,
            IReadOnlyList<string> args,
            AbsolutePath workingDirectory,
            AbsolutePath statePath,
            AbsolutePath outputLog)
        {
            gate.Wait(Ct);
            try
            {
                return (MockServerTasks.Start(projectPath, Configuration, args, workingDirectory, statePath, outputLog,
                    TimeSpan.FromSeconds(60)), null);
            }
            catch (Exception exception)
            {
                return (null, exception);
            }
        }
    }

    /// <summary>
    /// The other process of <see cref="StartAndStop_RunTheMockServerInTheBackground"/>, which runs this assembly again;
    /// explicit, so it never runs on its own.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task OtherProcess_ReadsAndStopsTheMockServer()
    {
        var statePath = Environment.GetEnvironmentVariable(StateFileVariable);
        var resultPath = Environment.GetEnvironmentVariable(ResultFileVariable);
        Assert.SkipWhen(statePath is null || resultPath is null, "Only runs as part of the mock server lifecycle test.");

        var stateFile = AbsolutePath.Create(statePath!);
        var read = MockServerTasks.Read(stateFile);
        var stopped = MockServerTasks.Stop(stateFile);

        await File.WriteAllTextAsync(resultPath!, JsonSerializer.Serialize(new[] { read, stopped }), Ct);
    }
}
