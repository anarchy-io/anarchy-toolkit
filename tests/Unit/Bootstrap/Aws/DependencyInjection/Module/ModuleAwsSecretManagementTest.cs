using Amazon.KeyManagementService;
using Anarchy.Toolkit.Bootstrap.Aws.DependencyInjection.Module;
using Anarchy.Toolkit.Bootstrap.Aws.Service.AppSecret;
using Anarchy.Toolkit.Bootstrap.Core.Service;
using Anarchy.Toolkit.Bootstrap.Service.AppSecret;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Bootstrap.Aws.DependencyInjection.Module;

public class ModuleAwsSecretManagementTest
{
    private static IHostEnvironment Environment(string name) =>
        Mock.Of<IHostEnvironment>(e => e.EnvironmentName == name);

    [Fact]
    public void RegisterServices_Locally_UsesInMemorySecrets()
    {
        var services = new ServiceCollection();

        new ModuleAwsSecretManagement().RegisterServices(services, new ConfigurationBuilder().Build(),
            Environment("Development"));

        services.Where(d => d.ServiceType == typeof(ISecretManagementService))
            .Should().ContainSingle().Which.ImplementationType.Should().Be(typeof(InMemoryAppSecretService));
    }

    [Fact]
    public void RegisterServices_Remotely_UsesKmsOverTheRegisteredClient()
    {
        var kms = Mock.Of<IAmazonKeyManagementService>();
        var services = new ServiceCollection().AddSingleton(kms);

        new ModuleAwsSecretManagement().RegisterServices(services, new ConfigurationBuilder().Build(),
            Environment("Production"));

        services.Where(d => d.ServiceType == typeof(IAmazonKeyManagementService)).Should().ContainSingle()
            .Which.ImplementationInstance.Should().BeSameAs(kms);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<ISecretManagementService>().Should().BeOfType<KmsAppSecretService>();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void RegisterServices_KeepsPreRegisteredServices(string environmentName)
    {
        var serviceTypes = environmentName == "Production"
            ? new[] { typeof(ISecretManagementService), typeof(IAmazonKeyManagementService) }
            : [typeof(ISecretManagementService)];

        ServiceRegistrationOverrides.AssertPreRegisteredServicesSurvive(
            services => new ModuleAwsSecretManagement().RegisterServices(services, new ConfigurationBuilder().Build(),
                Environment(environmentName)),
            serviceTypes);
    }
}
