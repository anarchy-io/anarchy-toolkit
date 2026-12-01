using Anarchy.Toolkit.Runtime.Web.Ui.Composition;
using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Presentation.Presenter;
using Anarchy.Toolkit.Runtime.Web.Ui.Presentation.Service;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// <see cref="IServiceCollection"/> extensions registering the toolkit UI presentation layer.
/// </summary>
public static partial class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the toolkit UI on any web application: Razor components with interactive server rendering, the
        /// HTTP context accessor and the presentation services. No login is required; the cookie session is an
        /// opt-in add-on (<see cref="ToolkitUiBuilder.AddCookieSession"/>).
        /// </summary>
        /// <example>
        /// <code language="csharp">
        /// builder.Services.AddToolkitUi();
        /// // ...
        /// app.UseToolkitUi();
        /// app.MapToolkitUi();
        /// app.MapRazorComponents&lt;App&gt;().AddInteractiveServerRenderMode();
        /// </code>
        /// </example>
        /// <param name="configure">Configures the routing options and the opt-in add-ons.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddToolkitUi(Action<ToolkitUiBuilder>? configure = null)
        {
            var builder = new ToolkitUiBuilder(services);
            configure?.Invoke(builder);

            services.AddHttpContextAccessor();
            services.AddRazorComponents().AddInteractiveServerComponents();

            return services.AddToolkitUiPresentation(builder.RoutingOptions);
        }

        /// <summary>
        /// Registers the circuit-scoped UI services (notifications, JSON modal) and the generic presenters used by
        /// the toolkit components.
        /// </summary>
        /// <remarks>
        /// Registers <see cref="UiRoutingOptions"/> as a singleton and <see cref="JsonModalState"/>,
        /// <see cref="NotificationService"/>, <see cref="BasePresenter"/> and <see cref="JsonRenderPresenter"/> as
        /// scoped services. <see cref="LoginPresenter"/> is registered by the cookie session add-on
        /// (<see cref="ToolkitUiBuilder.AddCookieSession"/>). Called by <c>AddToolkitUi</c>.
        /// </remarks>
        /// <param name="routingOptions">How rendered links are built, replacing any registered options; when omitted, the registered options are kept, or a new <see cref="UiRoutingOptions"/> is added.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddToolkitUiPresentation(UiRoutingOptions? routingOptions = null)
        {
            if (routingOptions is null)
            {
                services.TryAddSingleton(new UiRoutingOptions());
            }
            else
            {
                services.Replace(ServiceDescriptor.Singleton(routingOptions));
            }

            services.TryAddScoped<JsonModalState>();
            services.TryAddScoped<NotificationService>();
            services.TryAddScoped<BasePresenter>();
            services.TryAddScoped<JsonRenderPresenter>();
            return services;
        }
    }
}
