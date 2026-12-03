using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Samples.Worker.Composition;
using AwesomeAssertions;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Samples.Testing.Worker;

/// <summary>Validates the sample worker's service registrations without starting its hosted services.</summary>
public class SampleWorkerDependencyInjectionTest
{
    [Fact]
    public void WorkerServices_AreValidAndResolvable()
    {
        using var entryPoint = new ValidatingWorkerEntryPoint();

        entryPoint.App.Services.Should().NotBeNull();
    }

    private sealed class ValidatingWorkerEntryPoint : WorkerEntryPointBase<SampleWorkerStartup>
    {
        protected override void ConfigureHostBuilder(IHostBuilder builder)
        {
            builder
                .UseEnvironment(Environments.Development)
                .UseDefaultServiceProvider(options => {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                });
        }
    }
}
