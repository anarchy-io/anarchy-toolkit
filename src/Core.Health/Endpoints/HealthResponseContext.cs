namespace Anarchy.Toolkit.Core.Health.Endpoints;

/// <summary>
/// What a host tells an <see cref="IHealthResponseWriter"/> about the request it answers.
/// </summary>
/// <param name="ExposeDetails">
/// The resolved <see cref="HealthEndpointOptions.ExposeDetails"/>: whether exception text may appear in the body
/// (on in local environments and off in deployed ones unless configured).
/// </param>
/// <param name="Options">The endpoint options in effect.</param>
public sealed record HealthResponseContext(bool ExposeDetails, HealthEndpointOptions Options);
