using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public class ScaffoldedToolkitGuidanceTest
{
    [Theory]
    [InlineData(ApplicationKind.Api)]
    [InlineData(ApplicationKind.Ui)]
    [InlineData(ApplicationKind.Job)]
    public void Startup_ExplainsToolkitRegistrationsAndOptionalSerilog(ApplicationKind kind)
    {
        var files = Render(new ApplicationSpec(kind, "Orders"));
        var startup = files.Single(file => file.Key.StartsWith("Composition/", StringComparison.Ordinal)
                                           && file.Key.EndsWith("Startup.cs", StringComparison.Ordinal)).Value;

        startup.Should().Contain("ICoreTelemetry")
            .And.Contain("IAppSettings")
            .And.Contain("singleton")
            .And.Contain("AddSerilogTelemetry");
    }

    [Fact]
    public void ApplicationReadme_ExplainsToolkitCompositionAndOptionalSerilog()
    {
        var context = new ApplicationContext(new ApplicationSpec(ApplicationKind.Api, "Orders"), "Orders", "Orders", null,
            (5000, 5001), null);

        var readme = ApplicationTemplates.ApplicationReadme(context, SolutionLayout.Default);

        readme.Should().Contain("## Toolkit composition")
            .And.Contain("IAppSettings")
            .And.Contain("AddCoreTelemetry()")
            .And.Contain("AddSerilogTelemetry");
    }

    [Fact]
    public void EntryPoints_DescribeToolkitCompositionAndRegistrationRequirements()
    {
        var api = Render(new ApplicationSpec(ApplicationKind.Api, "Orders") { ApiLambda = true });
        var job = Render(new ApplicationSpec(ApplicationKind.Job, "Orders") { EventLambda = true });
        var oneShotJob = Render(new ApplicationSpec(ApplicationKind.Job, "Orders") { JobMode = JobExecutionMode.Once });

        api["EntryPoint.cs"].Should().Contain("host-builder callbacks");
        api["EntryPointLambda.cs"].Should().Contain("ICoreTelemetry/IAppSettings");
        job["EntryPoint.cs"].Should().Contain("ConfigureHostBuilder")
            .And.Contain("IAppSettings");
        job["EntryPointLambda.cs"].Should().Contain("ICoreTelemetry")
            .And.Contain("IAppSettings");
        oneShotJob["EntryPointLocal.cs"].Should().Contain("scoped Toolkit host")
            .And.Contain("Register additional application and Toolkit dependencies in Startup");
    }

    private static IReadOnlyDictionary<string, string> Render(ApplicationSpec app) =>
        ApplicationTemplates.Render(new ApplicationContext(app, "Orders", "Orders", null, (5000, 5001), null));
}
