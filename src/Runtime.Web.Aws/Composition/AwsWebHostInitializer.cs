using Anarchy.Toolkit.Bootstrap.Aws.DependencyInjection.Module;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Runtime.Web.Aws.Composition;

/// <summary>The web host steps shared by every toolkit Lambda entry point and trigger.</summary>
internal static class AwsWebHostInitializer
{
    /// <summary>
    /// Runs <paramref name="configureWebHostBuilder"/> first, then adds <paramref name="configureAppConfiguration"/>'s
    /// sources and the environment variables, registers <see cref="HostKind.Lambda"/>, the trace id startup filter (once)
    /// and <see cref="ModuleAwsRequestContext"/>, and uses <typeparamref name="TStartup"/>.
    /// </summary>
    public static void Init<TStartup>(IWebHostBuilder builder,
                                      Action<IWebHostBuilder> configureWebHostBuilder,
                                      Action<WebHostBuilderContext, IConfigurationBuilder> configureAppConfiguration)
        where TStartup : class, IWebAppStartup
    {
        configureWebHostBuilder(builder);

        builder
            .ConfigureAppConfiguration((context, configuration) => {
                configureAppConfiguration(context, configuration);
                configuration.AddEnvironmentVariables();
            })
            .ConfigureServices((context, services) => {
                services.TryAddAppHostContext(HostKind.Lambda);
                services.TryAddEnumerable(ServiceDescriptor.Transient<IStartupFilter, AmazonTraceIdStartupFilter>());
                services.UseModule<ModuleAwsRequestContext>(context.Configuration, context.HostingEnvironment);
            })
            .UseStartup<TStartup>();
    }
}
