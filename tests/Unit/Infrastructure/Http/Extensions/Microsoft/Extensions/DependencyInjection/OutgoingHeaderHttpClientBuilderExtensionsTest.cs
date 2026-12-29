using Anarchy.Toolkit.Infrastructure.Http.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Testing.Fake.Http;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Http.Extensions.Microsoft.Extensions.DependencyInjection;

public class OutgoingHeaderHttpClientBuilderExtensionsTest
{
    [Fact]
    public async Task AddOutgoingHeader_WithTwoRegistrations_ForwardsBothOnlyOnConfiguredClient()
    {
        var ambient = new AsyncLocal<string?>();
        var sends = new List<(string? Trace, string? Region)>();
        var services = new ServiceCollection();
        services.AddSingleton(ambient);
        var builder = services.AddHttpClient("configured").ConfigurePrimaryHttpMessageHandler(CreatePrimaryHandler);
        services.AddHttpClient("unconfigured").ConfigurePrimaryHttpMessageHandler(CreatePrimaryHandler);

        builder.AddOutgoingHeader("X-Trace",
                handlerServices => handlerServices.GetRequiredService<AsyncLocal<string?>>().Value)
            .AddOutgoingHeader("X-Region", _ => "west")
            .Should().BeSameAs(builder);

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        using var configured = factory.CreateClient("configured");
        using var unconfigured = factory.CreateClient("unconfigured");
        ambient.Value = "trace";

        var cancellationToken = TestContext.Current.CancellationToken;
        using var configuredResponse = await configured.GetAsync("https://example.test/", cancellationToken);
        using var unconfiguredResponse = await unconfigured.GetAsync("https://example.test/", cancellationToken);

        sends.Should().Equal(("trace", "west"), (null, null));

        HttpMessageHandler CreatePrimaryHandler() => new DelegateHttpMessageHandler((request, _) => {
            sends.Add((ReadValue(request, "X-Trace"), ReadValue(request, "X-Region")));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void AddOutgoingHeader_WithNullOrBlankName_RejectsRegistration(string? name)
    {
        var builder = new ServiceCollection().AddHttpClient("client");

        Assert.ThrowsAny<ArgumentException>(() => builder.AddOutgoingHeader(name!, _ => "value"))
            .ParamName.Should().Be("name");
    }

    [Fact]
    public void AddOutgoingHeader_WithInvalidHeaderName_RejectsRegistration()
    {
        var builder = new ServiceCollection().AddHttpClient("client");

        Assert.Throws<FormatException>(() => builder.AddOutgoingHeader("Invalid Header", _ => "value"));
    }

    private static string? ReadValue(HttpRequestMessage request, string name) =>
        request.Headers.NonValidated.TryGetValues(name, out var values) ? values.Single() : null;
}
