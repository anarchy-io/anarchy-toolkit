using System.Diagnostics;
using System.Net;
using System.Text.Json;

namespace Anarchy.Toolkit.Testing.Automation.Helpers;

/// <summary>Starts a built host and reads its health endpoint.</summary>
public static class HealthProbe
{
    /// <summary>The instance health path of generated hosts.</summary>
    public const string InstancePath = "/health/instance";

    /// <summary>
    /// Runs the built <paramref name="project"/> (Release, no build) and returns the body of
    /// <c>http://localhost:{port}{path}</c> once it answers <c>200 OK</c>; the host is stopped afterwards.
    /// </summary>
    /// <exception cref="PresetVerificationException">The host exited, timed out or answered another status.</exception>
    public static async Task<JsonElement> ProbeAsync(string project, int port, IReadOnlyDictionary<string, string> environment,
        string path = InstancePath, TimeSpan? timeout = null, CancellationToken cancellationToken = default) =>
        (await ProbePathsAsync(project, port, environment, [path], timeout, cancellationToken))[path];

    /// <summary>
    /// Runs the built <paramref name="project"/> once (Release, no build) and returns the body of each of
    /// <paramref name="paths"/> on <c>http://localhost:{port}</c>, requested in order; the host is stopped afterwards.
    /// </summary>
    /// <exception cref="PresetVerificationException">The host exited, timed out or answered another status.</exception>
    public static async Task<IReadOnlyDictionary<string, JsonElement>> ProbePathsAsync(string project, int port,
        IReadOnlyDictionary<string, string> environment, IReadOnlyList<string> paths, TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var start = ProcessRunner.CreateStartInfo(Path.GetDirectoryName(project)!, "dotnet",
            ["run", "--project", Path.GetFileName(project), "-c", "Release", "--no-build"], environment);
        return await ProbePathsWithStartInfoAsync(project, port, paths, start, timeout, cancellationToken);
    }

    internal static async Task<IReadOnlyDictionary<string, JsonElement>> ProbePathsWithStartInfoAsync(
        string project,
        int port,
        IReadOnlyList<string> paths,
        ProcessStartInfo start,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout ?? TimeSpan.FromMinutes(2));
        using var streamsLifetime = new CancellationTokenSource();
        using var process = Process.Start(start) ?? throw new PresetVerificationException($"Could not start {project}.");
        var output = process.StandardOutput.ReadToEndAsync(streamsLifetime.Token);
        var errors = process.StandardError.ReadToEndAsync(streamsLifetime.Token);
        Exception? failure = null;
        Task<(string Output, string Errors)>? cleanup = null;
        try
        {
            using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var bodies = new Dictionary<string, JsonElement>();
            foreach (var path in paths.Distinct())
            {
                bodies[path] = await ReadAsync(path);
            }

            return bodies;

            async Task<JsonElement> ReadAsync(string path)
            {
                while (true)
                {
                    try
                    {
                        using var response = await client.GetAsync($"http://localhost:{port}{path}", deadline.Token);
                        var body = await response.Content.ReadAsStringAsync(deadline.Token);
                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            throw new PresetVerificationException($"{project} answered {(int)response.StatusCode}: {body}");
                        }

                        using var document = JsonDocument.Parse(body);
                        return document.RootElement.Clone();
                    }
                    catch (HttpRequestException) when (!deadline.IsCancellationRequested && !process.HasExited)
                    {
                        await Task.Delay(500, deadline.Token);
                    }
                }
            }
        }
        catch (Exception exception)
        {
            failure = exception;
            var requestInterrupted = exception is OperationCanceledException or HttpRequestException;
            var callerCanceled = requestInterrupted && cancellationToken.IsCancellationRequested;
            var timedOut = requestInterrupted && deadline.IsCancellationRequested;
            if (callerCanceled || timedOut || exception is HttpRequestException)
            {
                cleanup = ProcessRunner.StopProcessTreeAndObserveStreamsAsync(process, output, errors, streamsLifetime);
                var streams = await ObserveCleanupAsync(cleanup, failure);
                if (callerCanceled)
                {
                    throw new OperationCanceledException(exception.Message, exception, cancellationToken);
                }

                var message = timedOut ? "timed out" : "did not answer";
                throw new PresetVerificationException($"{project} {message}: {streams.Output}\n{streams.Errors}", exception);
            }

            throw;
        }
        finally
        {
            if (cleanup is null)
            {
                await ObserveCleanupAsync(ProcessRunner.StopProcessTreeAndObserveStreamsAsync(process, output, errors, streamsLifetime), failure);
            }
        }
    }

    private static async Task<(string Output, string Errors)> ObserveCleanupAsync(
        Task<(string Output, string Errors)> cleanup, Exception? failure)
    {
        try
        {
            return await cleanup;
        }
        catch (Exception cleanupFailure) when (failure is not null)
        {
            failure.Data["HealthProbe.CleanupException"] = cleanupFailure;
            return (string.Empty, string.Empty);
        }
    }
}
