using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Runtime;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;

public sealed class TestJobStartup(IHostEnvironment environment, IConfiguration configuration) : IStartup
{
    public void ConfigureServices(IServiceCollection services)
    {
        _ = configuration;
        services.AddSingleton(new HostProbe(services.FindAppHostContext()?.Kind, environment.IsLocal()));
    }
}
