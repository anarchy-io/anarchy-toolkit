using System.Text.Json.Serialization;

namespace Anarchy.Toolkit.Core.Health.Status;

/// <summary>
/// The JSON contract of the default <c>/health/status</c> response: an overview of the application's build and
/// environment with snake_case property names.
/// </summary>
/// <remarks>
/// Produced by <see cref="Endpoints.DefaultHealthResponseWriter"/> with <see cref="System.Text.Json.JsonSerializer"/>.
/// A custom <see cref="Endpoints.IHealthResponseWriter"/> may reuse it or write its own shape.
/// </remarks>
public sealed class ApplicationStatusOutput
{
    /// <summary>The name of the hosting assembly (<c>artifact_id</c>).</summary>
    [JsonPropertyName("artifact_id")]
    public required string ApplicationName { get; init; }

    /// <summary>The CI build number (<c>build_number</c>).</summary>
    [JsonPropertyName("build_number")]
    public string? BuildNumber { get; init; }

    /// <summary>The machine the application was built on (<c>build_machine</c>).</summary>
    [JsonPropertyName("build_machine")]
    public string? BuildMachineName { get; init; }

    /// <summary>The Git user that triggered the build (<c>built_by</c>).</summary>
    [JsonPropertyName("built_by")]
    public string? BuildUsername { get; init; }

    /// <summary>When the application was built (<c>built_when</c>).</summary>
    [JsonPropertyName("built_when")]
    public DateTimeOffset? BuildTimestamp { get; init; }

    /// <summary>The current time of the application's environment (<c>current_time</c>).</summary>
    [JsonPropertyName("current_time")]
    public DateTimeOffset SystemTime { get; init; }

    /// <summary>The Git SHA1 of the build's head commit (<c>git_sha1</c>).</summary>
    [JsonPropertyName("git_sha1")]
    public string? BuildCommitHash { get; init; }

    /// <summary>The host name of the running machine (<c>machine_name</c>).</summary>
    [JsonPropertyName("machine_name")]
    public required string MachineName { get; init; }

    /// <summary>The runbook URI (<c>runbook_uri</c>).</summary>
    [JsonPropertyName("runbook_uri")]
    public string? RunbookUri { get; init; }

    /// <summary>The up-time in whole seconds (<c>up_duration</c>).</summary>
    [JsonPropertyName("up_duration")]
    public int UptimeInSeconds { get; init; }

    /// <summary>When the application started (<c>up_since</c>).</summary>
    [JsonPropertyName("up_since")]
    public DateTimeOffset ApplicationStartTime { get; init; }

    /// <summary>The version of the hosting assembly (<c>version</c>).</summary>
    [JsonPropertyName("version")]
    public required string ApplicationVersion { get; init; }

    /// <summary>The operating system (<c>operating_system</c>).</summary>
    [JsonPropertyName("operating_system")]
    public required string OperatingSystem { get; init; }

    /// <summary>The CLR version (<c>runtime_version</c>).</summary>
    [JsonPropertyName("runtime_version")]
    public required string RuntimeVersion { get; init; }

    /// <summary>The target framework of the running assembly (<c>target_framework</c>).</summary>
    [JsonPropertyName("target_framework")]
    public string? TargetFramework { get; init; }

    /// <summary>Takes a snapshot of <paramref name="information"/>.</summary>
    /// <param name="information">The application information.</param>
    /// <returns>The status contract.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="information"/> is <see langword="null"/>.</exception>
    public static ApplicationStatusOutput FromInformation(ApplicationInformation information)
    {
        ArgumentNullException.ThrowIfNull(information);

        var systemTime = information.SystemTime;

        return new ApplicationStatusOutput
        {
            ApplicationName = information.ApplicationName,
            ApplicationStartTime = information.ApplicationStartTime,
            ApplicationVersion = information.ApplicationVersion,
            RuntimeVersion = information.RuntimeVersion,
            TargetFramework = information.TargetFramework,
            BuildCommitHash = information.BuildCommitHash,
            BuildMachineName = information.BuildMachineName,
            BuildTimestamp = information.BuildTimestamp,
            BuildUsername = information.BuildUsername,
            BuildNumber = information.BuildNumber,
            MachineName = information.MachineName,
            RunbookUri = information.RunbookUri,
            SystemTime = systemTime,
            UptimeInSeconds = (int)systemTime.Subtract(information.ApplicationStartTime).TotalSeconds,
            OperatingSystem = information.OperatingSystem,
        };
    }
}
