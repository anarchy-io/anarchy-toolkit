namespace Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;

/// <summary>The status code and JSON body written for an unhandled exception.</summary>
/// <param name="StatusCode">The HTTP status code.</param>
/// <param name="Body">The body, serialized as JSON with its runtime type.</param>
/// <param name="ContentType">The content type; <see langword="null"/> for <c>application/json</c>.</param>
public sealed record ExceptionResponse(int StatusCode, object Body, string? ContentType = null);
