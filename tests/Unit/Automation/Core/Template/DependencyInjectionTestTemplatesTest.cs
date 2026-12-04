using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public class DependencyInjectionTestTemplatesTest
{
    [Theory]
    [InlineData(ApplicationKind.Api, "Orders")]
    [InlineData(ApplicationKind.Ui, "Admin")]
    public void Render_FolderWebApplication_UsesItsStartupAndMirrorsProjectName(ApplicationKind kind, string name)
    {
        var files = DependencyInjectionTestTemplates.Render(SolutionLayout.Default, new ApplicationSpec(kind, name),
            "Company.Shop", "tests/Integration");

        files.Should().ContainSingle();
        var text = files[$"{name}/EntryPointDependencyInjectionTest.cs"];
        var folder = kind == ApplicationKind.Api ? "Apis" : "Ui";
        text.Should().Contain($"namespace Company.Shop.Tests.Integration.{name};")
            .And.Contain($"WebApplicationFactory<global::Company.Shop.Apps.{folder}.{name}.Composition.{name}Startup>")
            .And.Contain("validateDependencyInjection: true");
    }

    [Fact]
    public void Render_PrefixApplication_UsesPrefixStartupAndTestAlias()
    {
        var layout = new SolutionLayout(LayeringMode.Prefix, SolutionLayout.DefaultLayers);
        var files = DependencyInjectionTestTemplates.Render(layout, new ApplicationSpec(ApplicationKind.Api, "Orders"),
            "Shop", "specs/Acceptance");

        files.Should().ContainSingle();
        var text = files["Apps/Api/Orders/EntryPointDependencyInjectionTest.cs"];
        text.Should().Contain("namespace Shop.Specs.Acceptance.Apps.Api.Orders;")
            .And.Contain("WebApplicationFactory<global::Shop.Apps.Api.Orders.Composition.Startup>");
    }

    [Theory]
    [InlineData(JobExecutionMode.Worker, false)]
    [InlineData(JobExecutionMode.Worker, true)]
    [InlineData(JobExecutionMode.Once, false)]
    public void Render_Job_DoesNotGenerateWebFactoryTest(JobExecutionMode mode, bool container)
    {
        var app = new ApplicationSpec(ApplicationKind.Job, "Worker") { JobMode = mode, Container = container };

        DependencyInjectionTestTemplates.Render(SolutionLayout.Default, app, "Shop", "tests/Integration").Should().BeEmpty();
    }

    [Fact]
    public void Render_Cli_DoesNotGenerateWebFactoryTest()
    {
        var app = new ApplicationSpec(ApplicationKind.Cli, "Admin");

        DependencyInjectionTestTemplates.Render(SolutionLayout.Default, app, "Shop", "tests/Integration").Should().BeEmpty();
    }
}
