using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Newtonsoft.Json;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;

/// <summary>
/// The toolkit's <see cref="IExceptionResponseMapper"/>: <see cref="InvalidOperationException"/> and Newtonsoft
/// <see cref="JsonException"/> map to <c>400</c>, everything else to <c>500</c> (for a
/// <see cref="UnitOfWorkSessionException"/> the base exception decides).
/// </summary>
/// <remarks>
/// With details (<see cref="ExceptionHandlingOptions.IncludeExceptionDetails"/>, local environments by default) the
/// body is an <see cref="ExceptionReport"/>; without them it is a <see cref="RedactedExceptionReport"/> holding the
/// final exception type and <see cref="ExceptionHandlingOptions.GenericMessage"/>. With
/// <see cref="ExceptionHandlingOptions.UseProblemDetails"/> the body is a <see cref="ProblemDetails"/> following the
/// same rule.
/// </remarks>
/// <param name="options">The exception handling options.</param>
/// <param name="environment">The host environment; when <see langword="null"/>, details are included.</param>
public class DefaultExceptionResponseMapper(ExceptionHandlingOptions options, IHostEnvironment? environment)
    : IExceptionResponseMapper
{
    /// <summary>The <c>application/problem+json</c> content type.</summary>
    public const string ProblemJsonContentType = "application/problem+json";

    /// <inheritdoc />
    public virtual ExceptionResponse Map(HttpContext context, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var statusCode = GetStatusCode(exception);
        var includeDetails = options.IncludeExceptionDetails ?? environment?.IsLocal() ?? true;

        if (options.UseProblemDetails)
        {
            return new ExceptionResponse(statusCode, BuildProblemDetails(context, exception, statusCode, includeDetails),
                ProblemJsonContentType);
        }

        return includeDetails
            ? new ExceptionResponse(statusCode, new ExceptionReport(exception))
            : new ExceptionResponse(statusCode,
                new RedactedExceptionReport(options.GenericMessage, exception.GetType().FullName ?? exception.GetType().Name));
    }

    /// <summary>Chooses the status code of <paramref name="exception"/>.</summary>
    /// <param name="exception">The exception as thrown.</param>
    /// <returns>The HTTP status code.</returns>
    protected virtual int GetStatusCode(Exception exception)
    {
        var baseException = exception is UnitOfWorkSessionException ? exception.GetBaseException() : exception;

        return baseException switch
        {
            InvalidOperationException or JsonException => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status500InternalServerError
        };
    }

    private ProblemDetails BuildProblemDetails(HttpContext context, Exception exception, int statusCode, bool includeDetails)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = ReasonPhrases.GetReasonPhrase(statusCode),
            Type = $"https://httpstatuses.io/{statusCode}",
            Detail = includeDetails ? exception.Message : options.GenericMessage,
            Instance = context.Request.Path
        };
        problem.Extensions["exceptionType"] = exception.GetType().FullName ?? exception.GetType().Name;

        if (includeDetails)
        {
            var report = new ExceptionReport(exception);
            problem.Extensions["originalException"] = report.OriginalException;
            problem.Extensions["stack"] = report.Stack;
        }

        return problem;
    }
}
