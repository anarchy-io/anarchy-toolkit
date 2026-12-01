using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Anarchy.Toolkit.Bootstrap.Aws.DependencyInjection.Module;
using Anarchy.Toolkit.Bootstrap.Aws.Service.AppSecret;
using Anarchy.Toolkit.Bootstrap.Core.Service;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Bootstrap.Aws.DependencyInjection.Module;

public class ModuleAwsSecretsManagerTest
{
    [Fact]
    public void RegisterServices_KeepsPreRegisteredServices()
    {
        ServiceRegistrationOverrides.AssertPreRegisteredServicesSurvive(
            services => new ModuleAwsSecretsManager().RegisterServices(services, new ConfigurationBuilder().Build(),
                Mock.Of<IHostEnvironment>()),
            typeof(ISecretManagementService), typeof(IAmazonSecretsManager));
    }

    [Fact]
    public async Task SecretsManagerSecretService_ReadsAndCachesTheSecretFromTheRegisteredClient()
    {
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.Is<GetSecretValueRequest>(r => r.SecretId == "db"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetSecretValueResponse { SecretString = "s3cr3t" });
        var services = new ServiceCollection().AddSingleton(client.Object);
        new ModuleAwsSecretsManager().RegisterServices(services, new ConfigurationBuilder().Build(),
            Mock.Of<IHostEnvironment>());
        await using var provider = services.BuildServiceProvider();
        var secrets = provider.GetRequiredService<ISecretManagementService>();

        secrets.Should().BeOfType<SecretsManagerSecretService>();
        (await secrets.DecryptStringAsync("db", TestContext.Current.CancellationToken)).Should().Be("s3cr3t");
        (await secrets.DecryptStringAsync("db", TestContext.Current.CancellationToken)).Should().Be("s3cr3t");
        client.Verify(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
