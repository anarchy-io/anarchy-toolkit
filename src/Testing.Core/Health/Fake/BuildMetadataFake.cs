using Anarchy.Toolkit.Core.Health.Service.Health;

namespace Anarchy.Toolkit.Testing.Core.Health.Fake;

/// <summary>
/// Configurable in-memory <see cref="IBuildMetadata"/> implementation for tests.
/// </summary>
public sealed class BuildMetadataFake : IBuildMetadata
{
    /// <summary>
    /// Creates build metadata with generic test defaults and explicit per-field overrides.
    /// </summary>
    /// <param name="applicationName">The application name.</param>
    /// <param name="applicationVersion">The application version.</param>
    /// <param name="targetFramework">The target framework, if relevant to the scenario.</param>
    /// <param name="buildNumber">The CI build number, if relevant to the scenario.</param>
    /// <param name="buildMachineName">The build machine name, if relevant to the scenario.</param>
    /// <param name="buildUsername">The triggering Git user, if relevant to the scenario.</param>
    /// <param name="buildTimestamp">The build timestamp, if relevant to the scenario.</param>
    /// <param name="buildCommitHash">The build commit hash, if relevant to the scenario.</param>
    /// <param name="runbookUri">The runbook URI, if relevant to the scenario.</param>
    public BuildMetadataFake(
        string applicationName = "test-application",
        string applicationVersion = "1.0.0-test",
        string? targetFramework = null,
        string? buildNumber = null,
        string? buildMachineName = null,
        string? buildUsername = null,
        DateTimeOffset? buildTimestamp = null,
        string? buildCommitHash = null,
        string? runbookUri = null)
    {
        ApplicationName = applicationName;
        ApplicationVersion = applicationVersion;
        TargetFramework = targetFramework;
        BuildNumber = buildNumber;
        BuildMachineName = buildMachineName;
        BuildUsername = buildUsername;
        BuildTimestamp = buildTimestamp;
        BuildCommitHash = buildCommitHash;
        RunbookUri = runbookUri;
    }

    /// <inheritdoc/>
    public string ApplicationName { get; }

    /// <inheritdoc/>
    public string ApplicationVersion { get; }

    /// <inheritdoc/>
    public string? TargetFramework { get; }

    /// <inheritdoc/>
    public string? BuildNumber { get; }

    /// <inheritdoc/>
    public string? BuildMachineName { get; }

    /// <inheritdoc/>
    public string? BuildUsername { get; }

    /// <inheritdoc/>
    public DateTimeOffset? BuildTimestamp { get; }

    /// <inheritdoc/>
    public string? BuildCommitHash { get; }

    /// <inheritdoc/>
    public string? RunbookUri { get; }
}
