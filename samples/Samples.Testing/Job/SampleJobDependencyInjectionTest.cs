using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Samples.Job.Composition;
using AwesomeAssertions;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Samples.Testing.Job;

/// <summary>Validates the sample job's service registrations without starting its host.</summary>
public class SampleJobDependencyInjectionTest
{
    [Fact]
    public void JobServices_AreValidAndResolvable()
    {
        using var entryPoint = new ValidatingJobEntryPoint();

        entryPoint.Services.Should().NotBeNull();
    }

    private sealed class ValidatingJobEntryPoint : JobEntryPointBase<SampleJobStartup>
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

        public IServiceProvider Services => App.Services;
    }
}
