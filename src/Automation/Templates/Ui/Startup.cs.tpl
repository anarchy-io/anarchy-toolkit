using {{ModuleNamespace}};
using {{SettingsNamespace}};
using {{FakeAuthNamespace}};
using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Configuration;
using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Ui.Composition.Startup;
using Anarchy.Toolkit.Runtime.Web.Ui.Core.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Routing;

namespace {{Namespace}}.Composition;

public sealed class {{Startup}}(IWebHostEnvironment environment, IConfiguration configuration)
    : UiWebAppStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
{
    protected override string ApiName => "{{Title}}";

    /// <summary>
    /// Opts into the cookie session (off by default). Sessions target the host's own environment. List further environments, with the downstream API URLs
    /// of each, to let local users pick one at login.
    /// </summary>
    /// <remarks>
    /// Locally, users sign in against <see cref="FakeAuthEndpointRouteBuilderExtension"/>, which accepts any credentials. Authentication is
    /// yours to implement: point <c>AuthServiceBaseUrl</c> at your OAuth service and delete the fake.
    /// </remarks>
    protected override UiAuthenticationOptions GetUiAuthenticationOptions()
    {
        var settings = Configuration.Get<AppSettings>() ?? Configuration.BuildValidAppSettings<AppSettings>();
        var authService = Environment.IsLocal()
            ? FakeAuthEndpointRouteBuilderExtension.BaseUrl
            : settings.AuthServiceBaseUrl;

        return new UiAuthenticationOptions {
            Scope = settings.Scope,
            Environments = [
                new UiEnvironment(Environment.EnvironmentName, authService, new Dictionary<string, Uri>())
            ]
        };
    }

    protected override IServiceCollection ConfigureWebCustomServices(IServiceCollection services) =>
        base.ConfigureWebCustomServices(services)
            .UseModule(new ModuleLibBootstrap<ModuleAppSettings, AppSettings>(), Configuration, Environment);

    protected override void ConfigureUiEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapFakeAuthEndpoints()
            .MapToolkitUiComponents<Template.App>();
    }
}
