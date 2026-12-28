using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Service.Preset;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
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

    [Fact]
    public void Create_LeavesOutTheBannerVariantsWhenAPresetReplacesTheBanner()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-bootstrapper-").FullName;
        try
        {
            var preset = Path.Combine(root, "acme");
            Directory.CreateDirectory(preset);
            File.WriteAllText(Path.Combine(preset, "anarchy-preset.json"),
                """{ "id": "Acme", "boilerplate": [{ "source": "banner.sh", "target": "scripts/console/banner.sh", "overwrite": true }] }""");
            File.WriteAllText(Path.Combine(preset, "banner.sh"), "echo acme");
            var solution = Path.Combine(root, "solution");
            var plan = new SolutionPlan("Example", solution, SolutionLayout.Default, [])
            {
                TestKinds = [],
                Presets = [PresetCatalog.Load("acme", root)]
            };

            SolutionBootstrapper.Create(plan, ToolkitSolutionFixture.Versions);

            var console = Path.Combine(solution, "scripts", "console");
            File.ReadAllText(Path.Combine(console, "banner.sh")).Should().Be("echo acme");
            File.Exists(Path.Combine(console, "title.sh")).Should().BeTrue();
            File.Exists(Path.Combine(console, "banner-compact.sh")).Should().BeFalse();
            File.Exists(Path.Combine(console, "banner-wide.sh")).Should().BeFalse();
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Theory]
    [InlineData("missing.txt", "late.txt", "missing")]
    [InlineData("source.txt", "build/Build.cs/late.txt", "conflicts")]
    [InlineData("source.txt", "first.txt/late.txt", "conflicts")]
    public void Create_PreflightsOrderedPresetCopiesBeforeWriting(string source, string target, string error)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-bootstrapper-").FullName;
        try
        {
            var preset = Path.Combine(root, "preset");
            Directory.CreateDirectory(preset);
            File.WriteAllText(Path.Combine(preset, "source.txt"), "value");
            File.WriteAllText(Path.Combine(preset, "anarchy-preset.json"), $$"""
                {"id":"Acme","boilerplate":[
                  {"source":"source.txt","target":"first.txt"},
                  {"source":"{{source}}","target":"{{target}}"}
                ]}
                """);
            var solution = Path.Combine(root, "solution");
            var plan = new SolutionPlan("Example", solution, SolutionLayout.Default, [])
            {
                TestKinds = [],
                Presets = [PresetCatalog.Load("preset", root)]
            };

            var create = () => SolutionBootstrapper.Create(plan, ToolkitSolutionFixture.Versions);
            create.Should().Throw<Anarchy.Toolkit.Automation.Core.Service.Preset.Exceptions.InvalidPresetException>().WithMessage($"*{error}*");
            Directory.Exists(solution).Should().BeFalse();
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }
}
