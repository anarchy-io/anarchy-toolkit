namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>The kind of a host the preset acceptance run scaffolds and probes.</summary>
public enum AcceptanceHostKind
{
    /// <summary>A container API (<c>scaffold api --container</c>).</summary>
    ContainerApi = 1,

    /// <summary>A Lambda API (<c>scaffold api --lambda-api</c>), invoked in process by a local runner.</summary>
    LambdaApi = 2,

    /// <summary>A container job (<c>scaffold job --container</c>).</summary>
    ContainerJob = 3
}
