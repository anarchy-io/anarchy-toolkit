using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class SolutionBootstrapperTest
{
    [Fact]
    public void RequiresAuthService_JobOnlyPlan_ReturnsFalse()
    {
        var plan = new SolutionPlan("Shop", ".", SolutionLayout.Default, [new ApplicationSpec(ApplicationKind.Job, "Processor")]);

        SolutionBootstrapper.RequiresAuthService(plan).Should().BeFalse();
    }

    [Fact]
    public void RequiresAuthService_ApiPlan_ReturnsTrue()
    {
        var plan = new SolutionPlan("Shop", ".", SolutionLayout.Default, [new ApplicationSpec(ApplicationKind.Api, "Orders")]);

        SolutionBootstrapper.RequiresAuthService(plan).Should().BeTrue();
    }

    [Fact]
    public void RequiresAuthService_UiOnlyPlan_ReturnsTrue()
    {
        var plan = new SolutionPlan("Shop", ".", SolutionLayout.Default, [new ApplicationSpec(ApplicationKind.Ui, "Admin")]);

        SolutionBootstrapper.RequiresAuthService(plan).Should().BeTrue();
    }

    [Fact]
    public void RequiresAuthService_CliOnlyPlan_ReturnsFalse()
    {
        var plan = new SolutionPlan("Shop", ".", SolutionLayout.Default, [new ApplicationSpec(ApplicationKind.Cli, "Admin")]);

        SolutionBootstrapper.RequiresAuthService(plan).Should().BeFalse();
        plan.Ports.Should().BeEmpty();
    }

    [Theory]
    [InlineData(LayeringMode.Folder, "src/Tool/Tool.csproj")]
    [InlineData(LayeringMode.Prefix, "src/Apps.Tool/Apps.Tool.csproj")]
    public void MainProjectPath_SingleAppCli_IsTheCombinedApplication(LayeringMode mode, string expected)
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Cli, "Tool", mode: mode);

        SolutionBootstrapper.MainProjectPath(layout, [new ApplicationSpec(ApplicationKind.Cli, "Tool")]).Should().Be(expected);
    }

    [Theory]
    [InlineData(LayeringMode.Folder, false, "src/Library/Runtime/Runtime.csproj")]
    [InlineData(LayeringMode.Prefix, false, "src/Library.Runtime/Library.Runtime.csproj")]
    [InlineData(LayeringMode.Folder, true, "src/Shop/Shop.csproj")]
    [InlineData(LayeringMode.Prefix, true, "src/Apps.Shop/Apps.Shop.csproj")]
    public void MainProjectPath_SelectsTheSingleApplicationOrOutermostMonorepoLibrary(
        LayeringMode mode, bool singleApplication, string expected)
    {
        var layout = singleApplication
            ? SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Api, "Shop", mode: mode)
            : SolutionLayoutPresets.Create(SolutionLayoutPreset.Monorepo, mode: mode);

        SolutionBootstrapper.MainProjectPath(layout, [new ApplicationSpec(ApplicationKind.Api, "Shop")]).Should().Be(expected);
    }

    [Theory]
    [InlineData(LayeringMode.Folder, "src/Bootstrap/Bootstrap.csproj")]
    [InlineData(LayeringMode.Prefix, "src/Library.Bootstrap/Library.Bootstrap.csproj")]
    public void MainProjectPath_WithoutSingleApplicationProject_FallsBackToOutermostLibrary(LayeringMode mode, string expected)
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Api, "Shop", mode: mode);

        SolutionBootstrapper.MainProjectPath(layout, []).Should().Be(expected);
    }

    [Theory]
    [InlineData("Integration", "EndToEnd", "Integration")]
    [InlineData("EndToEnd", "Integration", "Integration")]
    [InlineData("Unit", "EndToEnd", "EndToEnd")]
    [InlineData("Unit", "Integration", "Integration")]
    public void SelectDependencyInjectionTestKind_PrefersIntegrationThenEndToEnd(string first, string second, string expected)
    {
        SolutionBootstrapper.SelectDependencyInjectionTestKind([first, second]).Should().Be(expected);
    }

    [Fact]
    public void SelectDependencyInjectionTestKind_WithoutIntegrationOrEndToEnd_ReturnsNull()
    {
        SolutionBootstrapper.SelectDependencyInjectionTestKind(["Unit"]).Should().BeNull();
        SolutionBootstrapper.SelectDependencyInjectionTestKind([]).Should().BeNull();
    }
}
