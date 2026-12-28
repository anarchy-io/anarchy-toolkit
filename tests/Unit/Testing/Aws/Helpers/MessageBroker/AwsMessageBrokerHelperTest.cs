using Anarchy.Toolkit.Bootstrap.Aws.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Testing.Aws.Helpers.MessageBroker;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Aws.Helpers.MessageBroker;

public sealed class AwsMessageBrokerHelperTest
{
    private const string SnsEndpoint = "https://sns.example.test";
    private const string SqsEndpoint = "https://sqs.example.test";

    [Fact]
    public void Constructor_WhenServiceEndpointsDiffer_ConfiguresEachClientWithItsOwnEndpoint()
    {
        var settings = Settings();

        using var helper = new AwsMessageBrokerHelper(settings);

        Uri.TryCreate(helper.ClientSns.Config.ServiceURL, UriKind.Absolute, out var sns).Should().BeTrue();
        Uri.TryCreate(helper.ClientSqs.Config.ServiceURL, UriKind.Absolute, out var sqs).Should().BeTrue();
        sns.Should().Be(new Uri(SnsEndpoint));
        sqs.Should().Be(new Uri(SqsEndpoint));
    }

    [Fact]
    public async Task DeleteQueueAsync_LogsADeletion()
    {
        using var telemetry = new TestTelemetry();
        using var helper = new AwsMessageBrokerHelper(Settings(), telemetry.Telemetry);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var delete = () => helper.DeleteQueueAsync("orders", cancellation.Token);

        await delete.Should().ThrowAsync<Exception>();
        telemetry.Logs.Should().Contain(log => log.Message.Contains("Deleting queue 'orders'"))
            .And.NotContain(log => log.Message.Contains("Purging queue"));
    }

    private static TestAwsAppSettings Settings() => new()
    {
        Aws = new AwsSettings
        {
            RegionName = "eu-west-1",
            ApiVersion = "2012-11-05",
            AccountId = "123456789012",
            EndpointSns = SnsEndpoint,
            EndpointSqs = SqsEndpoint,
            AccessKey = "access-key",
            SecretKey = "secret-key"
        }
    };

    private sealed record TestAwsAppSettings : IAwsAppSettings
    {
        public AwsSettings Aws { get; init; } = null!;
    }
}
