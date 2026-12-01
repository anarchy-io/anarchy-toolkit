using Anarchy.Toolkit.Bootstrap.Core.Service;
using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Bootstrap.Service.AppSecret;
using Anarchy.Toolkit.Bootstrap.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Bootstrap.Extensions.Microsoft.Extensions.DependencyInjection;

public class BootstrapServiceCollectionExtensionsTest
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("QA", false)]
    public void AddLocalSecretManagementFallback_RegistersTheInMemoryServiceOnlyLocally(string environmentName, bool registered)
    {
        var services = new ServiceCollection().AddLocalSecretManagementFallback(new Environment(environmentName));

        services.Any(d => d.ServiceType == typeof(ISecretManagementService) && d.ImplementationType == typeof(InMemoryAppSecretService))
            .Should().Be(registered);
    }

    [Fact]
    public void AddLocalSecretManagementFallback_KeepsAServiceRegisteredFirst()
    {
        var services = new ServiceCollection()
            .AddSingleton<ISecretManagementService, InMemoryAppSecretService>()
            .AddLocalSecretManagementFallback(new Environment("Development"));

        services.Count(d => d.ServiceType == typeof(ISecretManagementService)).Should().Be(1);
    }

    [Fact]
    public void AddApplicationContext_RegistersItOnce()
    {
        var services = new ServiceCollection().AddApplicationContext().AddApplicationContext();

        services.Single(d => d.ServiceType == typeof(IApplicationContext)).ImplementationType.Should().Be(typeof(ApplicationContext));
    }

    private sealed class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
