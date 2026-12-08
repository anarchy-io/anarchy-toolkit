using Anarchy.Toolkit.Testing.Helpers.Tests;
using AwesomeAssertions;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Helpers.Tests;

public sealed class TestHelperTest
{
    [Fact]
    public void TestHostEnvironment_WithoutOverrides_UsesDevelopmentDefaults()
    {
        var environment = TestHelper.TestHostEnvironment();

        environment.EnvironmentName.Should().Be(Environments.Development);
        environment.ApplicationName.Should().Be("Test");
        environment.ContentRootPath.Should().Be(AppContext.BaseDirectory);
    }

    [Fact]
    public void TestHostEnvironment_WithOverrides_UsesSuppliedValues()
    {
        var environment = TestHelper.TestHostEnvironment("Production", "orders", "./orders");

        environment.EnvironmentName.Should().Be("Production");
        environment.ApplicationName.Should().Be("orders");
        environment.ContentRootPath.Should().Be("./orders");
    }
}
