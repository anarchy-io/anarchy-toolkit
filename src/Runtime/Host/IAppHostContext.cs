namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Describes the host the application runs in. Every toolkit entry point registers one (with <c>TryAdd</c>, so an
/// earlier registration wins) before the startup's <c>ConfigureServices</c> runs.
/// </summary>
public interface IAppHostContext
{
    /// <summary>The kind of host.</summary>
    HostKind Kind { get; }
}
