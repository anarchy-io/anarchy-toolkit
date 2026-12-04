using Anarchy.Toolkit.Runtime.Web.MockServer.Ui.Service;
using Anarchy.Toolkit.Runtime.Web.MockServer.Ui.Ui.Template;
using Anarchy.Toolkit.Runtime.Web.Ui.Entity.Ui;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.AspNetCore.Builder;
using Anarchy.Toolkit.Runtime.Web.Ui.Extensions.Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Runtime.Web.MockServer.Ui.Extensions.Runtime.Web.MockServer;

/// <summary>
/// <see cref="MockServerBuilder"/> extensions serving the mock server UI.
/// </summary>
public static class MockServerBuilderExtensions
{
    /// <summary>The default path the UI is served under.</summary>
    public const string DefaultPath = MockServerHost.ControlPath + "/ui";

    // Hosts without a static web assets manifest of their own (e.g. a test project) use this package's.
    private static readonly string PackageAssemblyName = typeof(MockServerBuilderExtensions).Assembly.GetName().Name!;

    extension(MockServerBuilder server)
    {
        /// <summary>
        /// Serves the UI (expectations, received requests, middlewares and live logs) under <paramref name="path"/>,
        /// unless <c>--no-ui</c> is given. Paths under <c>/__mock</c> are neither matched nor recorded.
        /// </summary>
        /// <example>
        /// <code language="csharp">
        /// return await MockServerEntryPoint.RunAsync(args, server =&gt; server
        ///     .AddExpectationsFrom("mocks")
        ///     .UseUi());
        /// </code>
        /// </example>
        /// <param name="path">The path, <see cref="DefaultPath"/> by default.</param>
        /// <returns>The builder.</returns>
        public MockServerBuilder UseUi(string path = DefaultPath)
        {
            path = "/" + path.Trim('/');
            var context = new MockServerUiContext();

            return server
                .ConfigureWebApplication(web => {
                    if (!server.Options.Ui)
                    {
                        return;
                    }

                    web.WebHost.UseToolkitUiStaticWebAssetsManifest(web.Environment.ApplicationName, PackageAssemblyName);
                    web.Services.AddSingleton(context);
                    web.Services.AddToolkitUi(ui => ui.UseRouting(new UiRoutingOptions { PathBase = path }));
                })
                .ExtendPipeline((host, app) => {
                    if (!server.Options.Ui)
                    {
                        return;
                    }

                    context.Host = host;
                    // The branch keeps the UI's endpoints out of the global route table, so they never match mock requests.
                    app.MapToolkitUiBranch<App>(path, ui => ui.FallbackStaticWebAssets = [PackageAssemblyName]);
                })
                .AnnounceUi(host => server.Options.Ui ? host.BaseAddress.ToString().TrimEnd('/') + path + "/" : null);
        }
    }
}
