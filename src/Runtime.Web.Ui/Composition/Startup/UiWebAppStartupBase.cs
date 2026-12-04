using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Routing;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Runtime.Web.Ui.Composition.Startup;

/// <summary>
/// Startup base of an interactive-server Blazor UI with an optional cookie session.
/// </summary>
/// <remarks>
/// <para>
/// On top of <see cref="Anarchy.Toolkit.Runtime.Web.Composition.WebAppStartupBase{TAppSettingsDiModule, TAppSettings}"/> it
/// registers the toolkit UI (<c>AddToolkitUi</c>) with the routing options of <see cref="GetUiRoutingOptions"/>,
/// the cookie session add-on when <see cref="GetUiAuthenticationOptions"/> returns options (it returns
/// <see langword="null"/> by default, so the UI has no login), and whatever <see cref="ConfigureUi"/> adds.
/// </para>
/// <para>
/// <see cref="Configure"/> runs <c>UseToolkitHostUi</c>, maps the toolkit UI endpoints (<c>MapToolkitUi</c>: login/logout when the cookie
/// session is enabled), calls <see cref="ConfigureUiEndpoints"/>, and then maps the static assets (<c>MapToolkitUiStaticAssets</c>,
/// which serves <c>_framework/blazor.web.js</c>) unless <see cref="ConfigureUiEndpoints"/> already did or the host has no
/// static web assets endpoints manifest (opt out with <see cref="MapsStaticAssets"/>). It also logs the startup
/// information (<see cref="LogStartupInformation"/>; opt out with <see cref="LogsStartupInformation"/>).
/// </para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// public class Startup(IWebHostEnvironment environment, IConfiguration configuration)
///     : UiWebAppStartupBase&lt;MyAppSettingsDiModule, MyAppSettings&gt;(environment, configuration)
/// {
///     protected override string ApiName =&gt; "My UI";
///
///     protected override UiRoutingOptions GetUiRoutingOptions() =&gt; new() { EnableEnvironmentNamePathPrefix = true };
///
///     protected override void ConfigureUiEndpoints(IEndpointRouteBuilder endpoints)
///     {
///         endpoints.MapToolkitUiComponents&lt;App&gt;();
///     }
/// }
/// </code>
/// </example>
/// <typeparam name="TAppSettingsDiModule">The DI module that binds and registers <typeparamref name="TAppSettings"/>.</typeparam>
/// <typeparam name="TAppSettings">The application settings type.</typeparam>
/// <param name="environment">The web hosting environment.</param>
/// <param name="configuration">The application configuration.</param>
public abstract class UiWebAppStartupBase<TAppSettingsDiModule, TAppSettings>(
    IWebHostEnvironment environment,
    IConfiguration configuration)
    : WebAppStartupBase<TAppSettingsDiModule, TAppSettings>(environment, configuration)
    where TAppSettingsDiModule : class, IAppSettingsDiModule<TAppSettings>, new()
    where TAppSettings : class, IAppSettings
{
    /// <summary>
    /// Override to opt into the cookie session: return its options to add the OAuth login and environment catalog.
    /// </summary>
    /// <returns>The UI authentication options; <see langword="null"/> (no session) by default.</returns>
    protected virtual UiAuthenticationOptions? GetUiAuthenticationOptions() => null;

    /// <summary>
    /// Override to change how rendered links are built.
    /// </summary>
    /// <returns>The UI routing options; defaults to a new <see cref="UiRoutingOptions"/>.</returns>
    protected virtual UiRoutingOptions GetUiRoutingOptions() => new();

    /// <summary>
    /// Override to configure further UI add-ons. Runs after the routing options and, when enabled, the cookie session
    /// have been applied.
    /// </summary>
    /// <param name="ui">The toolkit UI builder.</param>
    protected virtual void ConfigureUi(ToolkitUiBuilder ui)
    {
    }

    /// <summary>Registers the toolkit UI (<c>AddToolkitUi</c>) in addition to the base services.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection, for chaining.</returns>
    protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services)
    {
        return base
            .ConfigureWebCustomServices(services)
            .AddToolkitUi(ui => {
                ui.UseRouting(GetUiRoutingOptions());

                if (GetUiAuthenticationOptions() is { } authOptions)
                {
                    ui.AddCookieSession(authOptions);
                }

                ConfigureUi(ui);
            });
    }

    /// <summary>
    /// Override to configure the UI endpoints (Razor components, controllers, static assets).
    /// Called within the UseEndpoints context, after the login/logout endpoints have been mapped.
    /// </summary>
    /// <remarks>
    /// Example usage:
    /// <code>
    /// protected override void ConfigureUiEndpoints(IEndpointRouteBuilder endpoints)
    /// {
    ///     endpoints
    ///         .MapRazorComponents&lt;App&gt;()
    ///         .AddInteractiveServerRenderMode();
    /// }
    /// </code>
    /// </remarks>
    /// <param name="endpoints">The endpoint route builder.</param>
    protected abstract void ConfigureUiEndpoints(IEndpointRouteBuilder endpoints);

    /// <summary>Configures the UI pipeline (<c>UseToolkitHostUi</c>) and maps the session and UI endpoints.</summary>
    /// <param name="app">The application builder.</param>
    public override void Configure(IApplicationBuilder app)
    {
        app
            .UseToolkitHostUi(Environment)
            .UseEndpoints(endpoints => {
                endpoints.MapToolkitUi();
                ConfigureUiEndpoints(endpoints);
                // On .NET 10 the Blazor script (_framework/blazor.web.js) is only served by the static assets endpoints.
                if (MapsStaticAssets)
                {
                    endpoints.MapToolkitUiStaticAssets();
                }
            });

        if (LogsStartupInformation && app.ApplicationServices.GetService<AppTelemetry>() is not null)
        {
            LogStartupInformation(app, this.CalledFrom());
        }
    }

    /// <summary>
    /// Whether <see cref="Configure"/> maps the static assets (<c>MapToolkitUiStaticAssets</c>, which serves
    /// <c>_framework/blazor.web.js</c>) after <see cref="ConfigureUiEndpoints"/>, unless it already did or the host has
    /// no static web assets endpoints manifest. <see langword="true"/> by default; override to opt out.
    /// </summary>
    protected virtual bool MapsStaticAssets => true;

    /// <summary>
    /// Whether <see cref="Configure"/> calls <see cref="LogStartupInformation"/> (when <see cref="AppTelemetry"/> is
    /// registered). <see langword="true"/> by default; override to opt out.
    /// </summary>
    protected virtual bool LogsStartupInformation => true;

    private bool _startupInformationRegistered;

    /// <summary>
    /// Logs the environment name and the <c>RUNTIME_HOST</c> environment variable (or <c>unknown</c>) once the
    /// application has started. <see cref="Configure"/> calls it unless <see cref="LogsStartupInformation"/> is
    /// <see langword="false"/>; further calls on the same startup do nothing.
    /// </summary>
    /// <param name="app">The application builder, used to resolve application telemetry and application lifetime.</param>
    /// <param name="caller">The call site attributed to the log entry.</param>
    protected void LogStartupInformation(IApplicationBuilder app, CallSite caller)
    {
        if (_startupInformationRegistered)
        {
            return;
        }

        _startupInformationRegistered = true;

        var telemetry = app.ApplicationServices.GetRequiredService<AppTelemetry>();
        var lifetime = app.ApplicationServices.GetRequiredService<IHostApplicationLifetime>();

        lifetime.ApplicationStarted.Register(() => {
            telemetry.Log(
                LogLevel.Information,
                caller,
                null,
                "Application has started with environment '{EnvironmentName}' and runtime host '{RuntimeHost}'",
                Environment.EnvironmentName,
                System.Environment.GetEnvironmentVariable("RUNTIME_HOST") ?? "unknown");
        });
    }
}
