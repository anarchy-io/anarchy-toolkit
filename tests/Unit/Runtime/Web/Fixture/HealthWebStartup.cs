using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Composition;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Fixture;

/// <summary>
/// A startup whose pipeline is the health middleware in front of a catch-all <c>"next"</c> response, with one scoped
/// failing check that counts its instances.
/// </summary>
public sealed class HealthWebStartup(IHostEnvironment environment, IConfiguration configuration) : IWebAppStartup
{
    public void ConfigureServices(IServiceCollection services)
    {
        _ = environment;
        _ = configuration;
        services.AddSingleton<ScopedCheckCounter>().AddHealthCheck<ScopedFailingCheck>();
    }

    public void Configure(IApplicationBuilder app)
    {
        app.UseToolkitHealthEndpoints()
            .UseToolkitHealthEndpoints()
            .Run(context => context.Response.WriteAsync("next", context.RequestAborted));
    }
}

public sealed class ScopedCheckCounter
{
    private int _instances;

    public int Instances => _instances;

    public void Increment() => Interlocked.Increment(ref _instances);
}

public sealed class ScopedFailingCheck : HealthCheckBase
{
    public ScopedFailingCheck(ScopedCheckCounter counter) => counter.Increment();

    protected override string Name => "scoped";

    protected override Task CheckAsync(CancellationToken cancellationToken) =>
        throw new InvalidOperationException("secret connection string");
}
