namespace Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;

/// <summary>
/// The error body written when exception details are not included: a generic message and the final exception type,
/// without inner messages, sources or the exception chain.
/// </summary>
/// <param name="FinalException">The generic message.</param>
/// <param name="ExceptionType">The full name of the exception type.</param>
public sealed record RedactedExceptionReport(string FinalException, string ExceptionType);
