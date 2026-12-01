namespace Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;

/// <summary>
/// Options of the toolkit exception handling (<c>ExceptionMiddleware</c> through
/// <see cref="DefaultExceptionResponseMapper"/>). Configure them with
/// <c>services.Configure&lt;ExceptionHandlingOptions&gt;(...)</c> or <c>AddToolkitExceptionHandling(...)</c>.
/// </summary>
public sealed class ExceptionHandlingOptions
{
    /// <summary>
    /// Whether error bodies carry the exception details (inner messages, the exception chain and its sources).
    /// <see langword="null"/> (the default) includes them only in local environments (<c>IsLocal()</c>); elsewhere
    /// the body keeps only the final exception type and a generic message.
    /// </summary>
    public bool? IncludeExceptionDetails { get; set; }

    /// <summary>
    /// Whether to answer with an RFC 9457 <c>application/problem+json</c> body instead of the toolkit
    /// <c>ExceptionReport</c>. The same redaction rule applies. Defaults to <see langword="false"/>.
    /// </summary>
    public bool UseProblemDetails { get; set; }

    /// <summary>The message written instead of the exception's own when details are not included.</summary>
    public string GenericMessage { get; set; } = "An error occurred while processing the request.";
}
