using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Entity;

public class SolutionLayoutTest
{
    [Theory]
    [InlineData(ApplicationKind.Api)]
    [InlineData(ApplicationKind.Job)]
    [InlineData(ApplicationKind.Ui)]
    [InlineData(ApplicationKind.Cli)]
    public void SingleApp_PlacesTheApplicationInItsFolderNamedAfterIt(ApplicationKind kind)
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, kind, "Shop");

        layout.IsSingleApplication.Should().BeTrue();
        layout.SingleApplicationName(kind).Should().Be("Shop");
        layout.ProjectPath(new ApplicationSpec(kind, "Shop")).Should().Be("src/Shop/Shop.csproj");
        layout.RootNamespace(new ApplicationSpec(kind, "Shop"), "Acme").Should().Be("Acme.Shop");
        layout.SupportsSharedAppSettings.Should().BeFalse();
    }

    [Theory]
    [InlineData(ApplicationKind.Api, "WebApi")]
    [InlineData(ApplicationKind.Job, "Worker")]
    [InlineData(ApplicationKind.Ui, "WebUi")]
    [InlineData(ApplicationKind.Cli, "Cli")]
    public void SingleApp_NamesTheApplicationAfterItsTypeInTheRuntimeLayer(ApplicationKind kind, string name)
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, kind);

        layout.Layers.Should().Equal("Core", "Infrastructure", "Bootstrap", "Runtime");
        layout.ApplicationLayer.Should().Be("Runtime");
        layout.ApplicationFolders.Should().Equal(new Dictionary<string, string> { [$"src/{name}"] = "Runtime" });
        ApplicationScaffolder.Validate(layout, new ApplicationSpec(kind, "Orders"), layout.Layers)
            .Should().Contain($"name it '{name}'");
        ApplicationScaffolder.Validate(layout, new ApplicationSpec(kind, name), layout.Layers).Should().BeNull();
    }

    [Fact]
    public void Cli_GoesToItsOwnApplicationFolderOrPrefix()
    {
        var app = new ApplicationSpec(ApplicationKind.Cli, "Admin");
        var prefix = new SolutionLayout(LayeringMode.Prefix, SolutionLayout.DefaultLayers);

        SolutionLayout.FolderOf(ApplicationKind.Cli).Should().Be("Cli");
        SolutionLayout.Default.Supports(ApplicationKind.Cli).Should().BeTrue();
        SolutionLayout.Default.ProjectPath(app).Should().Be("src/Apps/Cli/Admin/Admin.csproj");
        SolutionLayout.Default.RootNamespace(app, "Shop").Should().Be("Shop.Apps.Cli.Admin");
        SolutionLayout.Default.LibraryOf(ApplicationKind.Cli).Should().Be("src/Library/Runtime/Runtime.csproj");
        prefix.ProjectPath(app).Should().Be("src/Apps.Cli.Admin/Apps.Cli.Admin.csproj");
    }

    [Fact]
    public void SingleAppPrefix_CombinesACliWithApps()
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Cli, "Tool", mode: LayeringMode.Prefix);
        var app = new ApplicationSpec(ApplicationKind.Cli, "Tool");

        layout.ProjectPath(app).Should().Be("src/Apps.Tool/Apps.Tool.csproj");
        ApplicationScaffolder.Validate(layout, app, layout.Layers).Should().BeNull();
    }

    [Fact]
    public void SingleAppPrefix_UsesAnExplicitNameAndCombinesRuntimeWithApps()
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Ui, "Shop", mode: LayeringMode.Prefix);
        var app = new ApplicationSpec(ApplicationKind.Ui, "Shop");

        layout.IsSingleApplication.Should().BeTrue();
        layout.ApplicationLayer.Should().Be(SolutionLayout.AppsLayer);
        layout.Layers.Should().Equal("Core", "Infrastructure", "Bootstrap", "Apps");
        layout.LibraryLayers.Should().Equal("Core", "Infrastructure", "Bootstrap");
        layout.ProjectName(app).Should().Be("Apps.Shop");
        layout.ProjectPath(app).Should().Be("src/Apps.Shop/Apps.Shop.csproj");
        layout.RootNamespace(app, "Acme").Should().Be("Acme.Apps.Shop");
        layout.LibraryOf(app.Kind).Should().Be("src/Library.Bootstrap/Library.Bootstrap.csproj");
        layout.SingleApplicationName(app.Kind).Should().Be("Shop");
        ApplicationScaffolder.Validate(layout, app, layout.Layers).Should().BeNull();
        ApplicationScaffolder.Validate(layout, app with { Name = "Other" }, layout.Layers).Should().Contain("name it 'Shop'");
    }

    [Fact]
    public void PrefixLayersWithoutSingleApplicationIntent_DoNotGuessFromMissingRuntimeLayer()
    {
        var layout = new SolutionLayout(LayeringMode.Prefix, ["Core", "Infrastructure", "Bootstrap", "Apps"]);

        layout.IsSingleApplication.Should().BeFalse();
        layout.ProjectName(new ApplicationSpec(ApplicationKind.Api, "Orders")).Should().Be("Apps.Api.Orders");
        layout.LibraryLayers.Should().Equal("Core", "Infrastructure", "Bootstrap");
    }

    [Theory]
    [InlineData("App")]
    [InlineData("app")]
    public void App_IsRejectedAsAnApplicationName(string name)
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Api, name);

        ApplicationScaffolder.Validate(layout, new ApplicationSpec(ApplicationKind.Api, name), layout.Layers)
            .Should().Contain("macOS");
        ApplicationScaffolder.Validate(SolutionLayout.Default, new ApplicationSpec(ApplicationKind.Api, name), [])
            .Should().Contain("macOS");
    }

    [Fact]
    public void LibrariesUnderTheRootWithTheStandardApplicationFolders_AreNotASingleApp()
    {
        var layout = SolutionLayout.Default with { LibraryRoot = "src" };

        layout.IsSingleApplication.Should().BeFalse();
        layout.ProjectPath(new ApplicationSpec(ApplicationKind.Api, "Orders")).Should().Be("src/Apps/Apis/Orders/Orders.csproj");
    }

    [Fact]
    public void Packages_NamesEachLayersPackageAfterTheLayerAndHasNoApplications()
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.Packages);

        layout.Mode.Should().Be(LayeringMode.Prefix);
        layout.IsPackages.Should().BeTrue();
        layout.Layers.Should().Equal("Core", "Infrastructure", "Bootstrap", "Runtime");
        layout.LibraryProjectPath("Core").Should().Be("src/Core/Core.csproj");
        layout.LibraryNamespace("Runtime", "Acme.Toolkit").Should().Be("Acme.Toolkit.Runtime");
        layout.Supports(ApplicationKind.Api).Should().BeFalse();
        layout.SupportsSharedAppSettings.Should().BeFalse();
    }

    [Fact]
    public void PrefixLayoutWithTheAppsLayer_KeepsTheLibraryPrefix()
    {
        var layout = new SolutionLayout(LayeringMode.Prefix, SolutionLayout.DefaultLayers);

        layout.IsPackages.Should().BeFalse();
        layout.LibraryProjectPath("Core").Should().Be("src/Library.Core/Library.Core.csproj");
    }

    [Fact]
    public void Packages_IsSavedAsALayeringPreferenceAndNeedsPrefixModeWithoutApps()
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.Packages);
        var overrides = AutomationPreferences.LayoutOverrides(layout);

        overrides["packages"]!.GetValue<bool>().Should().BeTrue();
        AutomationPreferences.Parse("{}").ResolveLayout(overrides).Should().BeEquivalentTo(layout);
        LayeringConfiguration.Validate(layout with { Mode = LayeringMode.Folder, LibraryRoot = "src/Library" })
            .Should().Contain("a package monorepo (packages) uses prefix mode");
        LayeringConfiguration.Validate(layout with { Layers = SolutionLayout.DefaultLayers })
            .Should().ContainMatch("*has no Apps layer*");
    }
}
