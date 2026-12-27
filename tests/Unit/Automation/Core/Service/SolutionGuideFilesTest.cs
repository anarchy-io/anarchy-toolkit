using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class SolutionGuideFilesTest
{
    [Fact]
    public void WriteIfMissing_GivenEmptyRoot_WritesAgentsAndReadme()
    {
        var root = CreateRoot();
        try
        {
            var written = SolutionGuideFiles.WriteIfMissing(root, "MyApp", ".claude/skills");

            written.Should().BeEquivalentTo("AGENTS.md", "README.md");
            File.ReadAllText(Path.Combine(root, "AGENTS.md"))
                .Should()
                .Contain("MyApp")
                .And.Contain("`.claude/skills`")
                .And.Contain("`anarchy` skill");
            File.ReadAllText(Path.Combine(root, "README.md"))
                .Should()
                .StartWith("# MyApp")
                .And.Contain(SolutionGuideFiles.ReadmeMapBegin)
                .And.Contain(SolutionGuideFiles.ReadmeMapEnd);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void WriteIfMissing_GivenExistingFiles_KeepsThem()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, "AGENTS.md"), "mine");
            File.WriteAllText(Path.Combine(root, "README.md"), "my readme");

            SolutionGuideFiles.WriteIfMissing(root, "MyApp").Should().BeEmpty();

            File.ReadAllText(Path.Combine(root, "AGENTS.md")).Should().Be("mine");
            File.ReadAllText(Path.Combine(root, "README.md")).Should().Be("my readme");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void WriteIfMissing_GivenProjectReadmes_MapsThemWithTitles()
    {
        var root = CreateRoot();
        try
        {
            WriteReadme(root, "src/Core/Domain/README.md", "# MyApp.Domain\n\nText.");
            WriteReadme(root, "src/Api/bin/README.md", "# Binary");
            WriteReadme(root, "src/Api/obj/README.md", "# Object");
            WriteReadme(root, "src/Ui/node_modules/x/README.md", "# Module");
            WriteReadme(root, "src/.hidden/README.md", "# Hidden");
            WriteReadme(root, "tests/Unit/README.md", "# MyApp.Tests.Unit");
            WriteReadme(root, "build/README.md", "# Build host");

            SolutionGuideFiles.WriteIfMissing(root, "MyApp");

            File.ReadAllText(Path.Combine(root, "README.md"))
                .Should()
                .Contain("### Source")
                .And.Contain("- [MyApp.Domain](src/Core/Domain/README.md)")
                .And.Contain("### Tests")
                .And.Contain("- [MyApp.Tests.Unit](tests/Unit/README.md)")
                .And.Contain("### Build")
                .And.Contain("- [Build host](build/README.md)")
                .And.NotContain("Binary")
                .And.NotContain("Object")
                .And.NotContain("Module")
                .And.NotContain("Hidden");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void RefreshReadmeMap_GivenMarkers_RewritesOnlyTheBlock()
    {
        var root = CreateRoot();
        try
        {
            SolutionGuideFiles.WriteIfMissing(root, "MyApp");
            var path = Path.Combine(root, "README.md");
            File.WriteAllText(path, "# Mine\n\nIntro.\n\n" + File.ReadAllText(path)[File.ReadAllText(path).IndexOf("<!--", StringComparison.Ordinal)..] + "\nOutro.\n");
            WriteReadme(root, "src/Api/README.md", "# MyApp.Api");

            SolutionGuideFiles.RefreshReadmeMap(root).Should().BeTrue();

            File.ReadAllText(path)
                .Should()
                .StartWith("# Mine\n\nIntro.\n\n")
                .And.EndWith("\nOutro.\n")
                .And.Contain("- [MyApp.Api](src/Api/README.md)")
                .And.NotContain("No project READMEs yet.");
            SolutionGuideFiles.RefreshReadmeMap(root).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void RefreshReadmeMap_GivenReadmeWithoutMarkers_LeavesItUntouched()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, "README.md"), "# Mine\n");
            WriteReadme(root, "src/Api/README.md", "# MyApp.Api");

            SolutionGuideFiles.RefreshReadmeMap(root).Should().BeFalse();

            File.ReadAllText(Path.Combine(root, "README.md")).Should().Be("# Mine\n");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SyncReadmeMap_ReportsEachOutcomeAndWritesNothingInADryRun()
    {
        var root = CreateRoot();
        try
        {
            var path = Path.Combine(root, "README.md");
            SolutionGuideFiles.SyncReadmeMap(root).Status.Should().Be(SolutionGuideFiles.ReadmeMapStatus.NoReadme);
            File.Exists(path).Should().BeFalse();

            File.WriteAllText(path, "# Mine\n");
            SolutionGuideFiles.SyncReadmeMap(root).Status.Should().Be(SolutionGuideFiles.ReadmeMapStatus.NoMarkers);
            File.ReadAllText(path).Should().Be("# Mine\n");

            File.Delete(path);
            SolutionGuideFiles.WriteIfMissing(root, "MyApp");
            WriteReadme(root, "src/Api/README.md", "# MyApp.Api");
            var stale = File.ReadAllText(path);

            var preview = SolutionGuideFiles.SyncReadmeMap(root, dryRun: true);

            preview.Status.Should().Be(SolutionGuideFiles.ReadmeMapStatus.Updated);
            preview.Diff.Should().Contain("+- [MyApp.Api](src/Api/README.md)");
            File.ReadAllText(path).Should().Be(stale);

            SolutionGuideFiles.SyncReadmeMap(root).Should().Be(preview);
            File.ReadAllText(path).Should().Contain("- [MyApp.Api](src/Api/README.md)");
            SolutionGuideFiles.SyncReadmeMap(root).Should()
                .Be(new SolutionGuideFiles.ReadmeMapResult(SolutionGuideFiles.ReadmeMapStatus.Unchanged));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SolutionName_GivenSolutionFile_UsesItsName()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, "Shop.slnx"), "<Solution />");

            SolutionGuideFiles.SolutionName(root).Should().Be("Shop");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SolutionName_GivenFalloutParameters_UsesTheSolution()
    {
        var root = CreateRoot();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".fallout"));
            File.WriteAllText(Path.Combine(root, ".fallout", "parameters.json"), """{ "Solution": "Store.sln" }""");

            SolutionGuideFiles.SolutionName(root).Should().Be("Store");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SolutionName_GivenNothing_UsesTheFolderName()
    {
        var root = CreateRoot();
        try
        {
            SolutionGuideFiles.SolutionName(root).Should().Be(Path.GetFileName(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string CreateRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "anarchy-guide-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        return root;
    }

    private static void WriteReadme(string root, string path, string content)
    {
        var file = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
