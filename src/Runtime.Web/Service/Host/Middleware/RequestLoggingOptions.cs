namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

/// <summary>
/// Options of <see cref="LoggingMiddleware"/>. Configure them with
/// <c>services.Configure&lt;RequestLoggingOptions&gt;(...)</c>.
/// </summary>
public sealed class RequestLoggingOptions
{
    /// <summary>
    /// Whether <c>UseToolkitLogging</c> adds <see cref="LoggingMiddleware"/>. Defaults to <see langword="true"/>;
    /// when <see langword="false"/>, requests are neither logged nor timed by the toolkit.
    /// </summary>
    public bool Enabled { get; set; } = true;
}
