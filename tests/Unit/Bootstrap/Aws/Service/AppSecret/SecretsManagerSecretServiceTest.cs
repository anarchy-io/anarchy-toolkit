using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Anarchy.Toolkit.Bootstrap.Aws.Service.AppSecret;
using Anarchy.Toolkit.Bootstrap.Service.AppSecret.Exceptions;
using AwesomeAssertions;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Bootstrap.Aws.Service.AppSecret;

public class SecretsManagerSecretServiceTest
{
    [Fact]
    public async Task DecryptStringAsync_WrapsCallerCancellationFromTheClient()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), cancellation.Token))
            .Returns(() => {
                cancellation.Cancel();
                return Task.FromCanceled<GetSecretValueResponse>(cancellation.Token);
            });
        var service = new SecretsManagerSecretService(client.Object);

        Func<Task> decrypt = () => service.DecryptStringAsync("db", cancellation.Token);

        (await decrypt.Should().ThrowAsync<SecretRetrievalException>()).Which.InnerException
            .Should().BeAssignableTo<OperationCanceledException>()
            .Which.CancellationToken.Should().Be(cancellation.Token);
    }

    [Fact]
    public async Task DecryptStringWithCancellationAsync_PropagatesCallerCancellationFromTheClient()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), cancellation.Token))
            .Returns(() => {
                cancellation.Cancel();
                return Task.FromCanceled<GetSecretValueResponse>(cancellation.Token);
            });
        var service = new SecretsManagerSecretService(client.Object);

        Func<Task> decrypt = () => service.DecryptStringWithCancellationAsync("db", cancellation.Token);

        (await decrypt.Should().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Should().Be(cancellation.Token);
    }

    [Fact]
    public async Task DecryptStringWithCancellationAsync_WrapsUnrequestedCancellation()
    {
        var failure = new TaskCanceledException("The client timed out.");
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
        var service = new SecretsManagerSecretService(client.Object);

        Func<Task> decrypt = () => service.DecryptStringWithCancellationAsync("db", CancellationToken.None);

        (await decrypt.Should().ThrowAsync<SecretRetrievalException>()).Which.InnerException.Should().BeSameAs(failure);
    }

    [Fact]
    public async Task DecryptStringWithCancellationAsync_PreservesMissingStringException()
    {
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetSecretValueResponse());
        var service = new SecretsManagerSecretService(client.Object);

        Func<Task> decrypt = () => service.DecryptStringWithCancellationAsync("db", TestContext.Current.CancellationToken);

        await decrypt.Should().ThrowAsync<SecretNotFoundException>();
    }

    [Fact]
    public async Task DecryptStringWithCancellationAsync_SharesTheCacheWithDecryptStringAsync()
    {
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetSecretValueResponse { SecretString = "secret" });
        var service = new SecretsManagerSecretService(client.Object);

        await service.DecryptStringAsync("db", TestContext.Current.CancellationToken);
        var cached = await service.DecryptStringWithCancellationAsync("db", TestContext.Current.CancellationToken);

        cached.Should().Be("secret");
        client.Verify(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DecryptStringAsync_WrapsRetrievalFailure()
    {
        var failure = new AmazonSecretsManagerException("service unavailable");
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
        var service = new SecretsManagerSecretService(client.Object);

        Func<Task> decrypt = () => service.DecryptStringAsync("db", TestContext.Current.CancellationToken);

        (await decrypt.Should().ThrowAsync<SecretRetrievalException>()).Which.InnerException.Should().BeSameAs(failure);
    }

    [Fact]
    public async Task DecryptStringAsync_PreservesMissingStringException()
    {
        var client = new Mock<IAmazonSecretsManager>();
        client.Setup(c => c.GetSecretValueAsync(It.IsAny<GetSecretValueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetSecretValueResponse());
        var service = new SecretsManagerSecretService(client.Object);

        Func<Task> decrypt = () => service.DecryptStringAsync("db", TestContext.Current.CancellationToken);

        await decrypt.Should().ThrowAsync<SecretNotFoundException>();
    }
}
