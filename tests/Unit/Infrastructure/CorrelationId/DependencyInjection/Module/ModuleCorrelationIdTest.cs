using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.DependencyInjection.Module;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.CorrelationId.DependencyInjection.Module;

public class ModuleCorrelationIdTest
{
    private static CorrelationIdOptions Resolve(ModuleCorrelationId module, IConfiguration configuration)
    {
        using var provider = new ServiceCollection()
            .UseModule(module, configuration, Mock.Of<IHostEnvironment>())
            .BuildServiceProvider();

        return provider.GetRequiredService<CorrelationIdOptions>();
    }

    [Fact]
    public void RegisterServices_WithoutFactory_RegistersDefaultOptions()
    {
        var options = Resolve(new ModuleCorrelationId(), new ConfigurationBuilder().Build());

        options.Should().BeEquivalentTo(new CorrelationIdOptions());
    }

    [Fact]
    public void RegisterServices_WithFactory_BindsOptionsFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["CorrelationId:CorrelationIdHeaderName"] = "X-Correlation-Id",
                ["CorrelationId:Behavior"] = nameof(CorrelationIdBehavior.ThrowIfMissing),
            })
            .Build();

        var options = Resolve(
            new ModuleCorrelationId(config => config.GetSection("CorrelationId").Get<CorrelationIdOptions>()!),
            configuration);

        options.CorrelationIdHeaderName.Should().Be("X-Correlation-Id");
        options.Behavior.Should().Be(CorrelationIdBehavior.ThrowIfMissing);
    }

    [Fact]
    public void RegisterServices_WithoutFactory_PreservesExistingOptions()
    {
        var existing = new CorrelationIdOptions { CorrelationIdHeaderName = "X-Custom-Correlation" };
        var services = new ServiceCollection();
        services.AddSingleton(existing);

        new ModuleCorrelationId().RegisterServices(services, new ConfigurationBuilder().Build(), Mock.Of<IHostEnvironment>());
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<CorrelationIdOptions>().Should().BeSameAs(existing);
    }

    [Fact]
    public void RegisterServices_WithFactory_ReplacesAllPreviousOptions()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new CorrelationIdOptions());
        services.AddSingleton(new CorrelationIdOptions());
        var expected = new CorrelationIdOptions { CorrelationIdHeaderName = "X-Custom-Correlation" };

        new ModuleCorrelationId(_ => expected).RegisterServices(services, new ConfigurationBuilder().Build(), Mock.Of<IHostEnvironment>());
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<CorrelationIdOptions>().Should().BeSameAs(expected);
        provider.GetServices<CorrelationIdOptions>().Should().ContainSingle().Which.Should().BeSameAs(expected);
    }

    [Fact]
    public void AddCorrelationId_WithDelegate_LeavesRegistrationToCaller()
    {
        var services = new ServiceCollection();
        services.AddCorrelationId(collection => collection.AddSingleton(new CorrelationIdOptions()));

        services.Should().ContainSingle(descriptor => descriptor.ServiceType == typeof(CorrelationIdOptions));
    }
}
