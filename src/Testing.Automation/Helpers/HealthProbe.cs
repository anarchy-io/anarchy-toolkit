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
        using var process = Process.Start(start) ?? throw new PresetVerificationException($"Could not start {project}.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            using var client = new HttpClient();
            var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromMinutes(2));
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
                        using var response = await client.GetAsync($"http://localhost:{port}{path}", cancellationToken);
                        var body = await response.Content.ReadAsStringAsync(cancellationToken);
                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            throw new PresetVerificationException($"{project} answered {(int)response.StatusCode}: {body}");
                        }

                        using var document = JsonDocument.Parse(body);
                        return document.RootElement.Clone();
                    }
                    catch (HttpRequestException) when (DateTime.UtcNow < deadline && !process.HasExited)
                    {
                        await Task.Delay(500, cancellationToken);
                    }
                    catch (HttpRequestException exception)
                    {
                        process.Kill(entireProcessTree: true);
                        throw new PresetVerificationException($"{project} did not answer: {await output}\n{await errors}", exception);
                    }
                }
            }
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            await process.WaitForExitAsync(cancellationToken);
        }
    }
}
