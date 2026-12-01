namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Default <see cref="IAppHostContext"/> registered by the toolkit entry points.
/// </summary>
/// <param name="Kind">The kind of host.</param>
public sealed record AppHostContext(HostKind Kind) : IAppHostContext;
