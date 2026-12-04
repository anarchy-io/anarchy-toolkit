using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Api.Input;
using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Service.Host.Ui.Session;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc;

namespace Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Routing;

/// <summary>
/// <see cref="IEndpointRouteBuilder"/> extensions mapping the toolkit UI HTTP endpoints.
/// </summary>
public static class EndpointRouteBuilderExtensions
{
    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>
        /// Maps the toolkit UI endpoints: the session login/logout endpoints when the cookie session is registered
        /// with cookie authentication enabled; nothing otherwise.
        /// </summary>
        /// <returns>The endpoint route builder, for chaining.</returns>
        public IEndpointRouteBuilder MapToolkitUi()
        {
            if (endpoints.ServiceProvider.GetService<UiAuthenticationOptions>() is { EnableCookieAuth: true })
            {
                endpoints.MapToolkitUiSessionEndpoints();
            }

            return endpoints;
        }

        /// <summary>
        /// Maps the static assets (<c>MapStaticAssets</c>, which serves Blazor's <c>_framework/blazor.web.js</c> on
        /// .NET 10) from the first static web assets endpoints manifest found, unless they are already mapped.
        /// </summary>
        /// <remarks>
        /// Looks for <c>&lt;name&gt;.staticwebassets.endpoints.json</c> next to the application, trying the host's
        /// application name first and then <paramref name="fallbackApplicationNames"/> (e.g. the assembly of a UI
        /// package hosted by an application without a manifest of its own, such as a test project). Does nothing when
        /// no manifest exists. <c>UiWebAppStartupBase</c> calls it for you.
        /// </remarks>
        /// <param name="fallbackApplicationNames">Further manifest names to try, in order.</param>
        /// <returns>The endpoint route builder, for chaining.</returns>
        public IEndpointRouteBuilder MapToolkitUiStaticAssets(params string[] fallbackApplicationNames)
        {
            if (endpoints.DataSources.Any(source => source.GetType().Name == "StaticAssetsEndpointDataSource"))
            {
                return endpoints;
            }

            var applicationName = endpoints.ServiceProvider.GetService<IWebHostEnvironment>()?.ApplicationName;
            var manifest = new[] { applicationName }
                .Concat(fallbackApplicationNames)
                .OfType<string>()
                .Select(name => Path.Combine(AppContext.BaseDirectory, $"{name}.staticwebassets.endpoints.json"))
                .FirstOrDefault(File.Exists);
            if (manifest is not null)
            {
                endpoints.MapStaticAssets(manifest);
            }

            return endpoints;
        }

        /// <summary>
        /// Maps the root component <typeparamref name="TApp"/> as an interactive-server Blazor application
        /// (<c>MapRazorComponents&lt;TApp&gt;().AddInteractiveServerRenderMode()</c>).
        /// </summary>
        /// <typeparam name="TApp">The root component, usually <c>App</c>.</typeparam>
        /// <returns>The Razor components endpoint convention builder, for further conventions.</returns>
        public RazorComponentsEndpointConventionBuilder MapToolkitUiComponents<TApp>() where TApp : IComponent
        {
            return endpoints
                .MapRazorComponents<TApp>()
                .AddInteractiveServerRenderMode();
        }

        /// <summary>
        /// Maps the login (form POST, antiforgery-protected) and logout endpoints at the paths configured in
        /// <see cref="UiAuthenticationOptions"/>.
        /// </summary>
        /// <remarks>
        /// The login endpoint reads the <c>clientId</c>, <c>clientSecret</c> and <c>targetEnvironment</c> form fields
        /// and delegates to <see cref="UiSessionHandler.HandleLoginAsync"/>; the logout endpoint (GET) delegates to
        /// <see cref="UiSessionHandler.HandleLogoutAsync"/>. Both allow anonymous access. Requires
        /// <c>AddToolkitUiAuthentication</c> with cookie authentication enabled; <c>UiWebAppStartupBase</c> calls it
        /// automatically in that case.
        /// </remarks>
        /// <returns>The endpoint route builder, for chaining.</returns>
        public IEndpointRouteBuilder MapToolkitUiSessionEndpoints()
        {
            var options = endpoints.ServiceProvider.GetRequiredService<UiAuthenticationOptions>();

            endpoints
                .MapPost(options.PathBackendLogin,
                    (HttpContext context,
                     UiSessionHandler sessionHandler,
                     [FromForm(Name = "clientId")] string? clientId,
                     [FromForm(Name = "clientSecret")] string? clientSecret,
                     [FromForm(Name = "targetEnvironment")] string? targetEnvironment) =>
                        sessionHandler.HandleLoginAsync(
                            context,
                            new UiLoginRequest(clientId ?? string.Empty, clientSecret ?? string.Empty, targetEnvironment)))
                .AllowAnonymous();

            endpoints
                .MapGet(options.PathBackendLogout,
                    (HttpContext context, UiSessionHandler sessionHandler) => sessionHandler.HandleLogoutAsync(context))
                .AllowAnonymous();

            return endpoints;
        }
    }
}
