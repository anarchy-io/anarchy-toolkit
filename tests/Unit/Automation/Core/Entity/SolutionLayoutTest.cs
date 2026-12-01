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
    public void SingleApp_PlacesTheApplicationInItsFolderNamedAfterIt(ApplicationKind kind)
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, kind, "Shop");

        layout.IsSingleApplication.Should().BeTrue();
        layout.SingleApplicationName(kind).Should().Be("Shop");
        layout.ProjectPath(new ApplicationSpec(kind, "Shop")).Should().Be("src/Shop/Shop.csproj");
        layout.RootNamespace(new ApplicationSpec(kind, "Shop"), "Acme").Should().Be("Acme.Shop");
        layout.SupportsSharedAppSettings.Should().BeFalse();
    }

    [Fact]
    public void SingleApp_RejectsAnApplicationNotNamedAfterItsFolder()
    {
        var layout = SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp);

        ApplicationScaffolder.Validate(layout, new ApplicationSpec(ApplicationKind.Api, "Orders"), layout.Layers)
            .Should().Contain("name it 'App'");
        ApplicationScaffolder.Validate(layout, new ApplicationSpec(ApplicationKind.Api, "App"), layout.Layers).Should().BeNull();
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
