namespace Anarchy.Toolkit.Core.Health.Endpoints;

/// <summary>A buffered health response, ready for any transport.</summary>
/// <param name="StatusCode">The HTTP status code the writer chose.</param>
/// <param name="ContentType">The writer's content type.</param>
/// <param name="Body">The body bytes.</param>
public sealed record HealthEndpointResponse(int StatusCode, string ContentType, byte[] Body);
