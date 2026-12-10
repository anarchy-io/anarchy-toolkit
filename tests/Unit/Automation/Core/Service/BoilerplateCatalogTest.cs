using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Helpers.Files;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class BoilerplateCatalogTest
{
    private static string TempRoot() => Path.Combine(Path.GetTempPath(), "anarchy-catalog-" + Guid.NewGuid());

    [Fact]
    public void ListAndRead_ExposeThePackagedFiles()
    {
        BoilerplateCatalog.List().Should().Contain(["Makefile", ".gitignore", ".editorconfig", "scripts/build.anarchy.sh", "scripts/build.anarchy.ps1", ".agents/skills/anarchy/SKILL.md"]);
        BoilerplateCatalog.List().Should().NotContain("scripts/build.fallout.sh");
        BoilerplateCatalog.Read("Makefile").Should().Contain("include");
        BoilerplateCatalog.Read(".\\nope").Should().BeNull();
    }

    [Fact]
    public void Compare_ReportsMissingIdenticalAndDifferentFiles()
    {
        var root = TempRoot();
        try
        {
            Directory.CreateDirectory(root);
            SolutionScaffolder.Create(root, null, new ScaffoldOptions { Items = "Makefile,scripts/console" });
            // Without its markers, a changed managed script is compared as a whole file.
            var title = Path.Combine(root, "scripts", "console", "title.sh");
            File.WriteAllLines(title, File.ReadAllLines(title).Where(line => !line.Contains("anarchy-toolkit", StringComparison.Ordinal)).Append("echo mine"));
            File.WriteAllText(Path.Combine(root, ".gitignore"), "mine/\n");

            var result = BoilerplateCatalog.Compare(root, ["Makefile", "scripts/console", ".gitignore", ".editorconfig"]);

            result.Single(file => file.Path == "Makefile").Status.Should().Be(BoilerplateCatalog.FileStatus.Identical);
            result.Single(file => file.Path == ".editorconfig").Status.Should().Be(BoilerplateCatalog.FileStatus.Missing);
            result.Single(file => file.Path == "scripts/console/title.sh").Diff.Should().Contain("-echo mine");
            result.Single(file => file.Path == ".gitignore").Diff.Should().Contain(" mine/").And.Contain("+# >>> anarchy-toolkit");

            File.WriteAllText(Path.Combine(root, ".gitignore"), FileMerge(root));
            BoilerplateCatalog.Compare(root, [".gitignore"]).Single().Status.Should().Be(BoilerplateCatalog.FileStatus.Identical);

            var editorConfigPath = Path.Combine(root, ".editorconfig");
            File.WriteAllText(editorConfigPath, "[*]\nindent_size = 8\n");
            var editorConfig = BoilerplateCatalog.Compare(root, [".editorconfig"]).Should().ContainSingle().Which;
            editorConfig.Status.Should().Be(BoilerplateCatalog.FileStatus.Different);
            editorConfig.Diff.Should().Contain("+root = true");
            editorConfig.Diff.IndexOf("+# >>> anarchy-toolkit", StringComparison.Ordinal)
                .Should().BeLessThan(editorConfig.Diff.IndexOf(" [*]", StringComparison.Ordinal));

            var packagedEditorConfig = BoilerplateCatalog.Read(".editorconfig")!;
            File.WriteAllText(editorConfigPath, FileHelper.MergeManagedBlock(
                File.ReadAllText(editorConfigPath), packagedEditorConfig, skipExistingLines: false, placeBlockFirst: true));
            BoilerplateCatalog.Compare(root, [".editorconfig"]).Single().Status.Should().Be(BoilerplateCatalog.FileStatus.Identical);

            var unknown = () => BoilerplateCatalog.Compare(root, ["nope"]);
            unknown.Should().Throw<ArgumentException>().WithMessage("*nope*");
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
    public void Makefile_IncludesTheOptionalPresetTargetFolderInsideTheManagedBlock()
    {
        var makefile = BoilerplateCatalog.Read("Makefile");

        makefile.Should().Contain("-include $(wildcard $(SCRIPTS_DIR)/make/extra/*.mk)");
        makefile.IndexOf("make/extra", StringComparison.Ordinal).Should().BeLessThan(makefile.IndexOf("%:", StringComparison.Ordinal));
        BoilerplateCatalog.Read("scripts/make/help.sh").Should().Contain("extra/*.mk");
    }

    [Fact]
    public void Compare_And_Sync_ManagedMakefile_TouchOnlyTheBlock()
    {
        var root = TempRoot();
        try
        {
            Directory.CreateDirectory(root);
            SolutionScaffolder.Create(root, null, new ScaffoldOptions { Items = "Makefile" });
            var makefile = Path.Combine(root, "Makefile");
            var packaged = File.ReadAllText(makefile);
            var outdated = packaged.Replace("ifndef MAKEFILE_PATH", "ifndef OLD_MAKEFILE_PATH", StringComparison.Ordinal) + "\nmine:\n\techo mine\n";
            File.WriteAllText(makefile, outdated);

            var diff = BoilerplateCatalog.Compare(root, ["Makefile"]).Single();
            diff.Status.Should().Be(BoilerplateCatalog.FileStatus.Different);
            diff.Diff.Should().Contain("-ifndef OLD_MAKEFILE_PATH").And.Contain("+ifndef MAKEFILE_PATH").And.NotContain("-mine:");

            SolutionScaffolder.Create(root, null, new ScaffoldOptions { Items = "Makefile", AppendExisting = true });

            File.ReadAllText(makefile).Should().Be(packaged + "\nmine:\n\techo mine\n");
            BoilerplateCatalog.Compare(root, ["Makefile"]).Single().Status.Should().Be(BoilerplateCatalog.FileStatus.Identical);

            File.WriteAllText(makefile, "mine:\n\techo unmanaged\n");
            var conflict = () => SolutionScaffolder.Create(root, null, new ScaffoldOptions { Items = "Makefile", AppendExisting = true });
            conflict.Should().Throw<InvalidOperationException>().WithMessage("*overwrite*");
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
    public void Create_GivenDryRun_ReportsWithoutWriting()
    {
        var root = TempRoot();
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "Makefile"), "mine");
            File.WriteAllText(Path.Combine(root, ".gitignore"), "mine/\n");
            var messages = new List<string>();

            SolutionScaffolder.Create(root, null, new ScaffoldOptions
            {
                Items = "Makefile,scripts/console,.gitignore",
                AppendExisting = true,
                DryRun = true,
                Log = messages.Add
            });

            messages.Should().Contain(message => message.StartsWith("Conflict: Makefile"))
                .And.Contain("Create: scripts/console/title.sh")
                .And.Contain(message => message.StartsWith("Update the managed block of .gitignore") && message.Contains("+.fallout/temp"));
            Directory.EnumerateFileSystemEntries(root).Select(Path.GetFileName).Should().BeEquivalentTo("Makefile", ".gitignore");
            File.ReadAllText(Path.Combine(root, ".gitignore")).Should().Be("mine/\n");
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
    public void UnifiedDiff_GroupsChangesIntoHunksWithContext()
    {
        var before = string.Join('\n', Enumerable.Range(1, 20)) + "\n";
        var after = string.Join('\n', Enumerable.Range(1, 20).Where(line => line != 19).Select(line => line == 2 ? "two" : line.ToString())) + "\n";

        UnifiedDiff.Create("f", before, after).Should().Be(
            "--- a/f\n+++ b/f\n" +
            "@@ -1,5 +1,5 @@\n 1\n-2\n+two\n 3\n 4\n 5\n" +
            "@@ -16,5 +16,4 @@\n 16\n 17\n 18\n-19\n 20\n");
        UnifiedDiff.Create("f", before, before.ReplaceLineEndings("\r\n")).Should().BeEmpty();
    }

    private static string FileMerge(string root) => FileHelper.MergeManagedBlock(
        File.ReadAllText(Path.Combine(root, ".gitignore")), BoilerplateCatalog.Read(".gitignore")!,
        skipExistingLines: true, placeBlockFirst: true);
}
