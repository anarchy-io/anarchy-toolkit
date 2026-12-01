namespace Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;

/// <summary>
/// Maps an unhandled exception to the HTTP response written by <c>ExceptionMiddleware</c>.
/// </summary>
/// <remarks>
/// Resolved from the request services on every failed request; the toolkit registers
/// <see cref="DefaultExceptionResponseMapper"/> with <c>TryAdd</c>, so register your own before it (or
/// <c>Replace</c> it after) to change status codes or bodies.
/// </remarks>
public interface IExceptionResponseMapper
{
    /// <summary>Maps <paramref name="exception"/> to a response.</summary>
    /// <param name="context">The failed request.</param>
    /// <param name="exception">The exception as thrown (a <c>UnitOfWorkSessionException</c> is not unwrapped).</param>
    /// <returns>The status code and body to write.</returns>
    ExceptionResponse Map(HttpContext context, Exception exception);
}
