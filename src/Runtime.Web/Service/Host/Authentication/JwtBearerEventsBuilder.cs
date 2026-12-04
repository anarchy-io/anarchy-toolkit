using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Authentication;

/// <summary>
/// Builds the <see cref="JwtBearerEvents"/> used by the toolkit JWT bearer authentication, logging token validation
/// successes, authentication failures and challenges through the
/// <see cref="AppTelemetry"/> resolved from request services.
/// </summary>
public static class JwtBearerEventsBuilder
{
    /// <summary>
    /// Creates the events with the logging handlers, then chains the handlers <paramref name="configure"/> sets: for
    /// each event the toolkit's handler runs first, then the custom one.
    /// </summary>
    /// <param name="configure">Sets custom handlers on an empty <see cref="JwtBearerEvents"/>; <see langword="null"/> adds none.</param>
    /// <returns>The composed events.</returns>
    public static JwtBearerEvents Build(Action<JwtBearerEvents>? configure)
    {
        var events = Build();
        if (configure is null)
        {
            return events;
        }

        var custom = new JwtBearerEvents();
        configure(custom);

        var (messageReceived, tokenValidated, failed, challenge, forbidden) =
            (events.OnMessageReceived, events.OnTokenValidated, events.OnAuthenticationFailed, events.OnChallenge, events.OnForbidden);
        events.OnMessageReceived = async context => { await messageReceived(context); await custom.OnMessageReceived(context); };
        events.OnTokenValidated = async context => { await tokenValidated(context); await custom.OnTokenValidated(context); };
        events.OnAuthenticationFailed = async context => { await failed(context); await custom.OnAuthenticationFailed(context); };
        events.OnChallenge = async context => { await challenge(context); await custom.OnChallenge(context); };
        events.OnForbidden = async context => { await forbidden(context); await custom.OnForbidden(context); };

        return events;
    }

    /// <summary>Creates a new <see cref="JwtBearerEvents"/> instance with logging handlers.</summary>
    /// <returns>The configured events.</returns>
    public static JwtBearerEvents Build()
    {
        return new JwtBearerEvents
        {
            OnTokenValidated = context => {
                context
                    .HttpContext
                    .RequestServices
                    .GetRequiredService<AppTelemetry>()
                    .Log(
                        LogLevel.Information,
                        context.CalledFrom(),
                        null,
                        "JWT authentication succeeded, client '{ClientId}' authorized",
                        context.Principal?.Identity?.Name ?? "unknown");
                return Task.CompletedTask;
            },
            OnAuthenticationFailed = context => {
                context
                    .HttpContext
                    .RequestServices
                    .GetRequiredService<AppTelemetry>()
                    .Log(
                        LogLevel.Error,
                        context.CalledFrom(),
                        context.Exception,
                        "JWT authentication failed");
                return Task.CompletedTask;
            },
            OnChallenge = context => {
                context
                    .HttpContext
                    .RequestServices
                    .GetRequiredService<AppTelemetry>()
                    .Log(
                        LogLevel.Warning,
                        context.CalledFrom(),
                        null,
                        "JWT challenge triggered. Error: {Error}, Description: {Description}",
                        context.Error,
                        context.ErrorDescription);

                return Task.CompletedTask;
            }
        };
    }
}
