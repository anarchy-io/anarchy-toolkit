using Anarchy.Toolkit.Bootstrap.Host;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Host.Exceptions;
using Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Host;

public class AppHostBuilderBlocksTest
{
    [Fact]
    public void CreateJobBuilder_ReturnsTheBuilderBeforeBuild_SoTheProgramCanAddToIt()
    {
        var builder = AppHostBuilder.CreateJobBuilder<TestJobStartup>();
        builder.ConfigureServices(services => services.AddSingleton(new Marker()));

        using var host = builder.Build();

        host.Services.GetService<Marker>().Should().NotBeNull();
        host.Services.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.Job);
        host.Services.GetRequiredService<HostProbe>().Kind.Should().Be(HostKind.Job);
    }

    [Fact]
    public void CreateWorkerBuilder_RegistersTheWorkerKind()
    {
        using var host = AppHostBuilder.CreateWorkerBuilder<TestJobStartup>(options: new AppHostOptions { UseSystemd = false }).Build();

        host.Services.GetRequiredService<IAppHostContext>().Kind.Should().Be(HostKind.Worker);
    }

    [Fact]
    public void UseStartup_WithARuntimeType_ConfiguresServicesThroughIt()
    {
        using var host = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
            .UseStartup(typeof(TestJobStartup), AppRunner.Types.Job)
            .Build();

        host.Services.GetService<HostProbe>().Should().NotBeNull();
        host.Services.GetRequiredService<AppRunner>().Should().NotBeNull();
    }

    [Fact]
    public void UseStartup_WithATypeThatIsNoStartup_Throws()
    {
        var act = () => Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder().UseStartup(typeof(Marker), AppRunner.Types.Job);

        act.Should().Throw<MissingStartupInterfaceException>();
    }

    private sealed class Marker;
}
