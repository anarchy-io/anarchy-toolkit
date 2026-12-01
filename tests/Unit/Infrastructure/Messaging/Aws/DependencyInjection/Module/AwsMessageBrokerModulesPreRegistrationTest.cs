using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Extensions.Microsoft.Extensions.DependencyInjection;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.DependencyInjection.Module;

public class AwsMessageBrokerModulesPreRegistrationTest
{
    private static readonly AwsMessagingOptions Options = new("eu-west-1", "123456789012");

    [Fact]
    public void ModuleSqsMessageBroker_KeepsServicesRegisteredBeforeIt()
    {
        var client = Mock.Of<IAmazonSQS>();
        var publisher = Mock.Of<IMessageBrokerPublisher>();
        var services = new ServiceCollection();
        services.AddScoped(_ => client);
        services.AddKeyedScoped(MessageBrokerPublisherKeys.Queue, (_, _) => publisher);

        services.UseModule(new ModuleSqsMessageBroker(_ => Options), new ConfigurationBuilder().Build(),
            Mock.Of<IHostEnvironment>());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<IAmazonSQS>().Should().BeSameAs(client);
        scope.ServiceProvider.GetRequiredKeyedService<IMessageBrokerPublisher>(MessageBrokerPublisherKeys.Queue)
            .Should().BeSameAs(publisher);
        services.Count(d => d.ServiceType == typeof(IAmazonSQS)).Should().Be(1);
    }

    [Fact]
    public void ModuleSnsMessageBroker_KeepsServicesRegisteredBeforeIt()
    {
        var client = Mock.Of<IAmazonSimpleNotificationService>();
        var publisher = Mock.Of<IMessageBrokerPublisher>();
        var services = new ServiceCollection();
        services.AddScoped(_ => client);
        services.AddKeyedScoped(MessageBrokerPublisherKeys.Topic, (_, _) => publisher);

        services.UseModule(new ModuleSnsMessageBroker(_ => Options), new ConfigurationBuilder().Build(),
            Mock.Of<IHostEnvironment>());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<IAmazonSimpleNotificationService>().Should().BeSameAs(client);
        scope.ServiceProvider.GetRequiredKeyedService<IMessageBrokerPublisher>(MessageBrokerPublisherKeys.Topic)
            .Should().BeSameAs(publisher);
    }

    [Fact]
    public void AddSqsMessageBroker_ReplacesPreviouslyRegisteredOptions()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new AwsMessagingOptions("us-east-1", "000000000000"));

        services.AddSqsMessageBroker(Options);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<AwsMessagingOptions>().Should().BeSameAs(Options);
        services.Count(d => d.ServiceType == typeof(AwsMessagingOptions)).Should().Be(1);
    }

    [Fact]
    public void AddSqsAndSnsMessageBroker_RegisterClientsScopedAndPublishersResolvable()
    {
        var services = new ServiceCollection();
        services.AddSingleton(AppTelemetry.Null);
        services.AddScoped(_ => Mock.Of<IAmazonSQS>());
        services.AddScoped(_ => Mock.Of<IAmazonSimpleNotificationService>());
        services.AddSqsMessageBroker(Options).AddSnsMessageBroker(Options);

        services.Should().NotContain(d => d.ServiceType == typeof(IAmazonSQS) && d.Lifetime != ServiceLifetime.Scoped);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredKeyedService<IMessageBrokerPublisher>(MessageBrokerPublisherKeys.Queue)
            .Should().NotBeNull();
        scope.ServiceProvider.GetRequiredKeyedService<IMessageBrokerPublisher>(MessageBrokerPublisherKeys.Topic)
            .Should().NotBeNull();
    }
}
