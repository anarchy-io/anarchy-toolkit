using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Fixture;

public sealed class TestWebStartup(IHostEnvironment environment, IConfiguration configuration) : IWebAppStartup
{
    public void ConfigureServices(IServiceCollection services)
    {
        _ = configuration;
        services.AddSingleton(new HostProbe(services.FindAppHostContext()?.Kind, environment.IsLocal()));
    }

    public void Configure(IApplicationBuilder app)
    {
    }
}
