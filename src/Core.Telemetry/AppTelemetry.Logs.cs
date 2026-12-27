using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;

namespace Anarchy.Toolkit.Core.Telemetry;

[SuppressMessage("Usage", "CA2254:Template should be a static expression",
    Justification = "Templates are supplied by the callers and prefixed with the call site.")]
public sealed partial class AppTelemetry
{
    #region Log

    /// <summary>Writes a log event prefixed with the call site.</summary>
    /// <param name="level">The level.</param>
    /// <param name="callSite">The call site, rendered as <c>[Class → Method]</c>.</param>
    /// <param name="exception">The exception associated with the event, if any.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void Log(LogLevel level, CallSite callSite, Exception? exception, string messageTemplate, params object?[] args) =>
        Log(level, callSite, default, exception, messageTemplate, args);

    /// <summary>Writes a log event with a stable event id, prefixed with the call site.</summary>
    /// <param name="level">The level.</param>
    /// <param name="callSite">The call site, rendered as <c>[Class → Method]</c>.</param>
    /// <param name="eventId">The stable id and name identifying this kind of event.</param>
    /// <param name="exception">The exception associated with the event, if any.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void Log(LogLevel level, CallSite callSite, EventId eventId, Exception? exception, string messageTemplate,
                    params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(callSite);
        if (!Logger.IsEnabled(level))
        {
            return;
        }

        Logger.Log(level, eventId, exception, "{CallSite} " + messageTemplate, [callSite.ToLogPrefix(), .. args]);
    }

    #endregion

    #region LogDebug

    /// <summary>Writes a <see cref="LogLevel.Debug"/> event prefixed with the call site.</summary>
    /// <param name="callSite">The call site.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void LogDebug(CallSite callSite, string messageTemplate, params object?[] args) =>
        Log(LogLevel.Debug, callSite, null, messageTemplate, args);

    #endregion

    #region LogInformation

    /// <summary>Writes a <see cref="LogLevel.Information"/> event prefixed with the call site.</summary>
    /// <param name="callSite">The call site.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void LogInformation(CallSite callSite, string messageTemplate, params object?[] args) =>
        Log(LogLevel.Information, callSite, null, messageTemplate, args);

    #endregion

    #region LogWarning

    /// <summary>Writes a <see cref="LogLevel.Warning"/> event prefixed with the call site.</summary>
    /// <param name="callSite">The call site.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void LogWarning(CallSite callSite, string messageTemplate, params object?[] args) =>
        Log(LogLevel.Warning, callSite, null, messageTemplate, args);

    /// <summary>Writes a <see cref="LogLevel.Warning"/> event with an exception, prefixed with the call site.</summary>
    /// <param name="callSite">The call site.</param>
    /// <param name="exception">The exception.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void LogWarning(CallSite callSite, Exception? exception, string messageTemplate, params object?[] args) =>
        Log(LogLevel.Warning, callSite, exception, messageTemplate, args);

    #endregion

    #region LogError

    /// <summary>Writes a <see cref="LogLevel.Error"/> event prefixed with the call site.</summary>
    /// <param name="callSite">The call site.</param>
    /// <param name="exception">The exception, if any.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void LogError(CallSite callSite, Exception? exception, string messageTemplate, params object?[] args) =>
        Log(LogLevel.Error, callSite, exception, messageTemplate, args);

    #endregion

    #region LogCritical

    /// <summary>Writes a <see cref="LogLevel.Critical"/> event prefixed with the call site.</summary>
    /// <param name="callSite">The call site.</param>
    /// <param name="exception">The exception, if any.</param>
    /// <param name="messageTemplate">The message template.</param>
    /// <param name="args">The template's values.</param>
    public void LogCritical(CallSite callSite, Exception? exception, string messageTemplate, params object?[] args) =>
        Log(LogLevel.Critical, callSite, exception, messageTemplate, args);

    #endregion

    #region TryLog

    private void TryLog(LogLevel level, CallSite callSite, Exception? exception, string messageTemplate, params object?[] args)
    {
        try
        {
            Log(level, callSite, exception, messageTemplate, args);
        }
        catch
        {
            // Logging is failing too; the caller's outcome still wins.
        }
    }

    #endregion
}
