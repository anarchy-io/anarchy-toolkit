using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class BuildHostScaffolderTest
{
    [Fact]
    public void Create_GivenAutomationBuildVersion_WritesTheAnarchyHostAndPackageReference()
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-host-" + Guid.NewGuid());
        try
        {
            BuildHostScaffolder.Create(root, automationBuildVersion: "1.2.3");

            ToolkitPackageVersions.AutomationBuild.Should().Be("Anarchy.Toolkit.Automation.Build");
            typeof(ToolkitPackageVersions).GetField("BuildFallout").Should().BeNull();
            typeof(BuildHostScaffolder).GetMethod(nameof(BuildHostScaffolder.Create), [typeof(string), typeof(string)])!.GetParameters()[1].Name
                .Should().Be("automationBuildVersion");
            File.ReadAllText(Path.Combine(root, "build", "_build.csproj"))
                .Should().Contain("<PackageReference Include=\"Anarchy.Toolkit.Automation.Build\" Version=\"1.2.3\" />")
                .And.Contain("<RootNamespace>Build</RootNamespace>")
                .And.Contain(@"<None Include=""..\.fallout\parameters.json"" Link="".fallout\parameters.json"" />");
            File.ReadAllText(Path.Combine(root, "build", "Build.cs"))
                .Should().Contain("class Build : AnarchyBuild,")
                .And.Contain("using Anarchy.Toolkit.Automation.Build.Extensions.Common;")
                .And.Contain("namespace Build;")
                .And.NotContain("using Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Common;")
                .And.NotContain("using Anarchy.Toolkit.Automation.Build;")
                .And.NotContain("using Fallout.Common;");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public void Create_WritesTheBuildReadmeUnlessItExists()
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-host-" + Guid.NewGuid());
        var kept = Path.Combine(Path.GetTempPath(), "anarchy-host-" + Guid.NewGuid());
        try
        {
            BuildHostScaffolder.Create(root, automationBuildVersion: null);
            Directory.CreateDirectory(Path.Combine(kept, "build"));
            File.WriteAllText(Path.Combine(kept, "build", "README.md"), "mine");
            BuildHostScaffolder.Create(kept, automationBuildVersion: null);

            File.ReadAllText(Path.Combine(root, "build", "README.md"))
                .Should().Contain("dotnet run --project build/_build.csproj")
                .And.Contain("scripts/build.anarchy.sh")
                .And.Contain("excluded from the solution builds")
                .And.Contain("build/Build.*.cs")
                .And.NotContain("{{");
            File.ReadAllText(Path.Combine(kept, "build", "README.md")).Should().Be("mine");
            BuildHostScaffolder.CreateReadme(kept).Should().BeFalse();
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            if (Directory.Exists(kept))
            {
                Directory.Delete(kept, true);
            }
        }
    }

    [Fact]
    public void Create_WithAPresetBuild_AddsItsPackagesBaseTypeAndInterfaces()
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-host-" + Guid.NewGuid());
        try
        {
            BuildHostScaffolder.Create(root, null, "Acme.Orders", new Anarchy.Toolkit.Automation.Core.Entity.Preset.PresetBuild
            {
                Packages = [new("Acme.Build", "3.0.0")],
                BaseType = "AcmeBuild",
                Interfaces = ["IContainerBuild"],
                Usings = ["Acme.Build"]
            });

            File.ReadAllText(Path.Combine(root, "build", "_build.csproj"))
                .Should().Contain("<PackageReference Include=\"Acme.Build\" />")
                .And.Contain("<RootNamespace>Acme.Orders.Build</RootNamespace>");
            File.ReadAllText(Path.Combine(root, "build", "Build.cs"))
                .Should().Contain("class Build : AcmeBuild,").And.Contain("IBuildTelemetry, IContainerBuild")
                .And.Contain("using Acme.Build;").And.Contain("namespace Acme.Orders.Build;");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Theory]
    [InlineData("Anarchy.Echoes", "Anarchy.Echoes.Build")]
    [InlineData("9-shop.class", "_9_shop._class.Build")]
    public void Create_GivenSolutionName_UsesAValidMatchingBuildNamespace(string solutionName, string expected)
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-host-" + Guid.NewGuid());
        try
        {
            BuildHostScaffolder.Create(root, null, solutionName);

            File.ReadAllText(Path.Combine(root, "build", "_build.csproj"))
                .Should().Contain($"<RootNamespace>{expected}</RootNamespace>")
                .And.Contain(@"<Content Include=""..\Directory.Build.props"" Link=""Directory.Build.props""");
            File.ReadAllText(Path.Combine(root, "build", "Build.cs")).Should().Contain($"namespace {expected};");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Theory]
    [InlineData(new string[0], "INuGetBuild,ILayeringBuild,IDependencyMapBuild,IDependencyUpgradeBuild,IGitHooksBuild,IBoilerplateBuild,IDockerBuild,IAgentSkillsBuild,IBuildTelemetry")]
    [InlineData(new[] { "IPackageHierarchyBuild" }, "INuGetBuild,IDependencyMapBuild,IDependencyUpgradeBuild,IGitHooksBuild,IBoilerplateBuild,IDockerBuild,IAgentSkillsBuild,IBuildTelemetry,IPackageHierarchyBuild")]
    [InlineData(new[] { "ITestEnvironmentBuild" }, "INuGetBuild,ILayeringBuild,IDependencyMapBuild,IDependencyUpgradeBuild,IGitHooksBuild,IBoilerplateBuild,IAgentSkillsBuild,IBuildTelemetry,ITestEnvironmentBuild")]
    [InlineData(new[] { "IAcmeBuild", "IContainerBuild" }, "INuGetBuild,ILayeringBuild,IDependencyMapBuild,IDependencyUpgradeBuild,IGitHooksBuild,IBoilerplateBuild,IDockerBuild,IAgentSkillsBuild,IBuildTelemetry,IAcmeBuild,IContainerBuild")]
    public void Create_ListsNoImpliedInterfaces(string[] presetInterfaces, string expected)
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-host-" + Guid.NewGuid());
        try
        {
            BuildHostScaffolder.Create(root, null, "Acme", new Anarchy.Toolkit.Automation.Core.Entity.Preset.PresetBuild { Interfaces = presetInterfaces });

            var source = File.ReadAllText(Path.Combine(root, "build", "Build.cs"));
            var header = source[(source.IndexOf("AnarchyBuild,", StringComparison.Ordinal) + "AnarchyBuild,".Length)..source.IndexOf('{', StringComparison.Ordinal)];
            string.Join(',', header.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).Should().Be(expected);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }
}
