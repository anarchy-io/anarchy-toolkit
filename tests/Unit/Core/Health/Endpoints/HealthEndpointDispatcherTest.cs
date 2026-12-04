using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Endpoints;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Health.Status;
using AwesomeAssertions;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Core.Health.Endpoints;

public class HealthEndpointDispatcherTest
{
    [Theory]
    [InlineData("/health/instance", HealthEndpoint.Instance)]
    [InlineData("/HEALTH/services", HealthEndpoint.Services)]
    [InlineData("/health/status", HealthEndpoint.Status)]
    [InlineData("/health/other", null)]
    [InlineData("", null)]
    public void Match_UsesTheDefaultPaths(string path, HealthEndpoint? expected)
    {
        HealthEndpointDispatcher.Match(new HealthEndpointOptions(), path).Should().Be(expected);
    }

    [Fact]
    public void Match_UsesTheConfiguredPaths()
    {
        var options = new HealthEndpointOptions
        {
            InstancePath = "/ping",
            ServicesPath = "/health/service",
            StatusPath = "/about"
        };

        HealthEndpointDispatcher.Match(options, "/health/service").Should().Be(HealthEndpoint.Services);
        HealthEndpointDispatcher.Match(options, "/health/services").Should().BeNull();
        HealthEndpointDispatcher.Match(options, "/ping").Should().Be(HealthEndpoint.Instance);
        HealthEndpointDispatcher.Match(options, "/about").Should().Be(HealthEndpoint.Status);
    }

    [Fact]
    public async Task RespondAsync_LetsACustomWriterAnswer200OnFailureWithTheFullReport()
    {
        var writer = new OkOnFailureWriter();
        var failing = new FailingCheck();

        var response = await HealthEndpointDispatcher.RespondAsync(HealthEndpoint.Services, writer,
            new HealthResponseContext(false, new HealthEndpointOptions()), () => [failing],
            () => throw new InvalidOperationException("not needed"), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(200);
        response.ContentType.Should().Be("text/plain");
        Encoding.UTF8.GetString(response.Body).Should().Be("failing:failed:boom");
        writer.Received!.Tests.Single().Duration.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
    }

    private sealed class FailingCheck : HealthCheckBase
    {
        protected override string Name => "failing";

        protected override Task CheckAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("boom");
    }

    private sealed class OkOnFailureWriter : IHealthResponseWriter
    {
        public HealthCheckReport? Received { get; private set; }

        public string ContentType => "text/plain";

        public Task<int> WriteInstanceAsync(Stream body, HealthResponseContext context, CancellationToken cancellationToken) =>
            Task.FromResult(204);

        public async Task<int> WriteReportAsync(Stream body,
                                                HealthCheckReport report,
                                                HealthResponseContext context,
                                                CancellationToken cancellationToken)
        {
            Received = report;
            var test = report.Tests.Single();
            await body.WriteAsync(Encoding.UTF8.GetBytes($"{test.Name}:{test.Result}:{test.Problem?.FinalException}"),
                cancellationToken);

            return 200;
        }

        public Task<int> WriteStatusAsync(Stream body,
                                          ApplicationInformation information,
                                          HealthResponseContext context,
                                          CancellationToken cancellationToken) =>
            Task.FromResult(200);
    }
}
