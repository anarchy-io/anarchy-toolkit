using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class MakeTargetFilesTest
{
    [Fact]
    public void PruneIncludes_DropsOnlyTheIncludesOfMissingTargetFiles()
    {
        const string makefile = "include $(SCRIPTS_DIR)/make/targets/globals.mk\ninclude $(SCRIPTS_DIR)/make/targets/apps.mk\n" +
                                "include $(SCRIPTS_DIR)/make/targets/packaging.mk\ninclude custom.mk\n";

        MakeTargetFiles.PruneIncludes(makefile, file => file != "apps.mk")
            .Should().Be("include $(SCRIPTS_DIR)/make/targets/globals.mk\ninclude $(SCRIPTS_DIR)/make/targets/packaging.mk\ninclude custom.mk\n");
    }

    [Fact]
    public void PackagedMakefile_IncludesEveryPackagedTargetFile()
    {
        var makefile = BoilerplateCatalog.Read("Makefile")!;
        var files = BoilerplateCatalog.List().Where(path => path.StartsWith(MakeTargetFiles.Folder + "/", StringComparison.Ordinal)).ToArray();

        files.Should().HaveCount(MakeTargetFiles.Optional.Count + 7);
        foreach (var file in files) makefile.Should().Contain($"include $(SCRIPTS_DIR)/make/targets/{Path.GetFileName(file)}\n");
        MakeTargetFiles.Optional.Should().OnlyContain(file => files.Contains($"{MakeTargetFiles.Folder}/{file}"));
    }

    [Theory]
    [InlineData(false, new[] { "apps.mk", "apps-monorepo.mk", "container.mk", "mock-server.mk", "packaging.mk", "packages.mk" })]
    [InlineData(true, new[] { "apps.mk", "apps-monorepo.mk", "container.mk", "mock-server.mk" })]
    public void Excluded_LeavesOutTheOptionalFilesANewSolutionDoesNotGetYet(bool packages, string[] expected)
    {
        MakeTargetFiles.Excluded(packages).Should().Equal(expected.Select(file => $"{MakeTargetFiles.Folder}/{file}"));
    }

    [Fact]
    public void Ensure_AddsTheMissingTargetFilesAndIncludesThem()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-make-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, MakeTargetFiles.Folder));
            File.WriteAllText(Path.Combine(root, MakeTargetFiles.Folder, "globals.mk"), "");
            File.WriteAllText(Path.Combine(root, "Makefile"),
                MakeTargetFiles.PruneIncludes(BoilerplateCatalog.Read("Makefile")!, file => file == "globals.mk"));

            MakeTargetFiles.Ensure(root, [MakeTargetFiles.Container]);

            File.Exists(Path.Combine(root, MakeTargetFiles.Folder, MakeTargetFiles.Container)).Should().BeTrue();
            File.ReadAllText(Path.Combine(root, "Makefile")).Should().Contain("include $(SCRIPTS_DIR)/make/targets/container.mk\n")
                .And.Contain("include $(SCRIPTS_DIR)/make/targets/globals.mk\n")
                .And.NotContain("apps.mk");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
