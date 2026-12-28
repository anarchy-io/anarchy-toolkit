using Anarchy.Toolkit.Testing.Automation;
using Anarchy.Toolkit.Testing.Automation.Helpers;
using AwesomeAssertions;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Automation.Helpers;

public sealed class HealthProbeTest
{
    [Fact]
    public async Task ProbeAsync_ReturnsTheResponse()
    {
        await using var fixture = new HttpFixture(HttpStatusCode.OK, "{\"status\":\"healthy\"}");
        var pidPath = Path.Combine(Path.GetTempPath(), $"anarchy-health-success-{Guid.NewGuid():N}.pid");
        var start = LongRunningStartInfo(pidPath);

        try
        {
            var result = await HealthProbe.ProbePathsWithStartInfoAsync(
                    "Fixture.csproj", fixture.Port, [HealthProbe.InstancePath], start, TimeSpan.FromSeconds(5),
                    TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            result[HealthProbe.InstancePath].GetProperty("status").GetString().Should().Be("healthy");
        }
        finally
        {
            await CleanupProcessAsync(pidPath, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ProbeAsync_DeadlineCancelsAHungRequest()
    {
        await using var fixture = new HttpFixture(null, null);
        var pidPath = Path.Combine(Path.GetTempPath(), $"anarchy-health-timeout-{Guid.NewGuid():N}.pid");
        var start = LongRunningStartInfo(pidPath);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var probe = () => HealthProbe.ProbePathsWithStartInfoAsync(
                    "Fixture.csproj", fixture.Port, [HealthProbe.InstancePath], start, TimeSpan.FromSeconds(2),
                    TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            (await probe.Should().ThrowAsync<PresetVerificationException>()).WithMessage("*timed out*");
            stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
            fixture.RequestAccepted.IsCompletedSuccessfully.Should().BeTrue();
        }
        finally
        {
            await CleanupProcessAsync(pidPath, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ProbeAsync_CallerCancellationRemainsObservableAndStopsTheHost()
    {
        await using var fixture = new HttpFixture(null, null);
        var pidPath = Path.Combine(Path.GetTempPath(), $"anarchy-health-cancel-{Guid.NewGuid():N}.pid");
        var start = LongRunningStartInfo(pidPath);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        try
        {
            var probeTask = HealthProbe.ProbePathsWithStartInfoAsync(
                "Fixture.csproj", fixture.Port, [HealthProbe.InstancePath], start, TimeSpan.FromSeconds(30), cancellation.Token);
            await fixture.RequestAccepted.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            startup.CancelAfter(TimeSpan.FromSeconds(5));
            await ReadProcessIdAsync(pidPath, startup.Token);

            await cancellation.CancelAsync();

            var probe = async () => await probeTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            (await probe.Should().ThrowAsync<OperationCanceledException>())
                .Which.CancellationToken.Should().Be(cancellation.Token);
            await AssertPidExitedAsync(pidPath);
        }
        finally
        {
            await cancellation.CancelAsync();
            await CleanupProcessAsync(pidPath, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ProbeAsync_NonSuccessStatusPreservesTheVerificationError()
    {
        await using var fixture = new HttpFixture(HttpStatusCode.ServiceUnavailable, "not ready");
        var pidPath = Path.Combine(Path.GetTempPath(), $"anarchy-health-status-{Guid.NewGuid():N}.pid");
        var start = LongRunningStartInfo(pidPath);

        try
        {
            var probe = () => HealthProbe.ProbePathsWithStartInfoAsync(
                    "Fixture.csproj", fixture.Port, [HealthProbe.InstancePath], start, TimeSpan.FromSeconds(5),
                    TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            (await probe.Should().ThrowAsync<PresetVerificationException>()).WithMessage("*answered 503: not ready*");
        }
        finally
        {
            await CleanupProcessAsync(pidPath, TestContext.Current.CancellationToken);
        }
    }

    private static ProcessStartInfo LongRunningStartInfo(string pidPath)
    {
        var (command, arguments) = OperatingSystem.IsWindows()
            ? ("powershell.exe", new[]
            {
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                """
                $child = Start-Process -FilePath powershell.exe -ArgumentList '-NoProfile','-NonInteractive','-Command','Start-Sleep -Seconds 30' -PassThru
                [IO.File]::WriteAllText($env:ANARCHY_CHILD_PID_PATH, $child.Id.ToString())
                $child.WaitForExit()
                """
            })
            : ("/bin/sh", new[] { "-c", $"sleep 30 & echo $! > '{pidPath}'; wait" });
        var start = ProcessRunner.CreateStartInfo(Directory.GetCurrentDirectory(), command, arguments,
            OperatingSystem.IsWindows() ? new Dictionary<string, string> { ["ANARCHY_CHILD_PID_PATH"] = pidPath } : null);
        return start;
    }

    private static async Task AssertPidExitedAsync(string pidPath)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var processId = await ReadProcessIdAsync(pidPath, timeout.Token);
        try
        {
            using var process = Process.GetProcessById(processId);
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (ArgumentException)
        {
            // The child already exited and was reaped before a Process wrapper was created.
        }
    }

    private static async Task<int> ReadProcessIdAsync(string pidPath, CancellationToken cancellationToken)
    {
        while (!File.Exists(pidPath))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }

        while (true)
        {
            var text = await File.ReadAllTextAsync(pidPath, cancellationToken);
            if (int.TryParse(text.Trim(), out var processId))
            {
                return processId;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }
    }

    private static async Task CleanupProcessAsync(string pidPath, CancellationToken cancellationToken)
    {
        try
        {
            if (File.Exists(pidPath) && int.TryParse(await File.ReadAllTextAsync(pidPath, cancellationToken), out var processId))
            {
                using var process = Process.GetProcessById(processId);
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(cancellationToken);
                }
            }
        }
        catch (ArgumentException)
        {
            // The child already exited.
        }

        File.Delete(pidPath);
    }

    private sealed class HttpFixture : IAsyncDisposable
    {
        public HttpFixture(HttpStatusCode? status, string? body)
        {
            _status = status;
            _body = body;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _server = ServeAsync(_lifetime.Token);
        }

        public int Port { get; }

        public Task RequestAccepted => _requestAccepted.Task;

        public async ValueTask DisposeAsync()
        {
            await _lifetime.CancelAsync();
            _listener.Stop();
            _client?.Dispose();
            try
            {
                await _server;
            }
            catch (OperationCanceledException)
            {
                // Expected during fixture teardown.
            }
            catch (ObjectDisposedException)
            {
                // The listener was stopped while accepting a connection.
            }

            _lifetime.Dispose();
        }

        private async Task ServeAsync(CancellationToken cancellationToken)
        {
            _client = await _listener.AcceptTcpClientAsync(cancellationToken);
            _requestAccepted.TrySetResult();
            if (_status is null)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return;
            }

            await using var stream = _client.GetStream();
            var headerEnd = Encoding.ASCII.GetBytes("\r\n\r\n");
            var matched = 0;
            var buffer = new byte[1024];
            while (matched < headerEnd.Length)
            {
                var count = await stream.ReadAsync(buffer, cancellationToken);
                if (count == 0)
                {
                    return;
                }

                for (var index = 0; index < count && matched < headerEnd.Length; index++)
                {
                    matched = buffer[index] == headerEnd[matched] ? matched + 1 : buffer[index] == headerEnd[0] ? 1 : 0;
                }
            }

            var responseBody = Encoding.UTF8.GetBytes(_body ?? string.Empty);
            var reason = _status switch
            {
                HttpStatusCode.OK => "OK",
                HttpStatusCode.ServiceUnavailable => "Service Unavailable",
                _ => string.Empty
            };
            var headers = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 {(int)_status.Value} {reason}\r\nContent-Length: {responseBody.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(headers, cancellationToken);
            await stream.WriteAsync(responseBody, cancellationToken);
        }

        private readonly CancellationTokenSource _lifetime = new();
        private readonly TcpListener _listener;
        private readonly HttpStatusCode? _status;
        private readonly string? _body;
        private readonly TaskCompletionSource _requestAccepted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Task _server;
        private TcpClient? _client;
    }
}
