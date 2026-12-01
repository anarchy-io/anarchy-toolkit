using Anarchy.Toolkit.Testing.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Extensions.Microsoft.Extensions.DependencyInjection;

public class TestTelemetryServiceCollectionExtensionsTest
{
    [Fact]
    public void AddTestTelemetry_AddsTheLoggerProviderOnce()
    {
        using var telemetry = new TestTelemetry();
        var services = new ServiceCollection();

        services.AddTestTelemetry(telemetry);
        services.AddTestTelemetry(telemetry);

        services.Where(d => d.ServiceType == typeof(ILoggerProvider)).Should().ContainSingle();
    }
}
