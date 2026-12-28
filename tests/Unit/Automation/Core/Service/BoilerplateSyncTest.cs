using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public sealed class BoilerplateSyncTest : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("anarchy-sync-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void PlanAndApply_RewriteManagedBlocksAndCreateMissingFilesOnly()
    {
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "Makefile,scripts/console" });
        var makefile = Path.Combine(_root, "Makefile");
        var packaged = File.ReadAllText(makefile);
        var end = packaged.IndexOf("# <<< anarchy-toolkit", StringComparison.Ordinal);
        File.WriteAllText(makefile, packaged[..end] + "stale: ;\n" + packaged[end..] + "mine: ;\n");
        var title = Path.Combine(_root, "scripts", "console", "title.sh");
        // A changed copy without the markers is not merged: sync skips it.
        File.WriteAllLines(title, File.ReadAllLines(title).Where(line => !line.Contains("anarchy-toolkit", StringComparison.Ordinal)).Append("echo mine"));
        File.Delete(Path.Combine(_root, "scripts", "console", BoilerplateCatalog.List()
            .First(path => path.StartsWith("scripts/console/", StringComparison.Ordinal) && path != "scripts/console/title.sh")["scripts/console/".Length..]));

        var plan = BoilerplateSync.Plan(_root, ["Makefile", "scripts/console"]);

        plan.Single(change => change.Path == "Makefile").Kind.Should().Be(BoilerplateSync.ChangeKind.UpdateBlock);
        plan.Single(change => change.Path == "scripts/console/title.sh").Kind.Should().Be(BoilerplateSync.ChangeKind.Skip);
        plan.Should().ContainSingle(change => change.Kind == BoilerplateSync.ChangeKind.Create);

        BoilerplateSync.Apply(_root, plan, _ => { });

        File.ReadAllText(makefile).Should().NotContain("stale:").And.Contain("mine: ;");
        File.ReadAllText(title).Should().Contain("echo mine");
        BoilerplateSync.Plan(_root, ["Makefile", "scripts/console"]).Should().ContainSingle()
            .Which.Kind.Should().Be(BoilerplateSync.ChangeKind.Skip);
    }

    [Fact]
    public void PlanAndApply_AddNewTargetsToAnUpToDateMakefileInOneRun()
    {
        const string newTarget = "scripts/make/targets/code-quality.mk";
        const string include = "include $(SCRIPTS_DIR)/make/targets/code-quality.mk";
        const string customInclude = "include $(SCRIPTS_DIR)/make/targets/custom.mk\n";
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "Makefile" });
        var makefile = Path.Combine(_root, "Makefile");
        File.AppendAllText(makefile, customInclude);
        var paths = new[] { "Makefile", newTarget };

        var comparison = BoilerplateCatalog.Compare(_root, paths).Single(file => file.Path == "Makefile");
        var plan = BoilerplateSync.Plan(_root, paths);

        comparison.Diff.Should().Contain($"+{include}");
        plan.Single(change => change.Path == "Makefile").Diff.Should().Be(comparison.Diff);
        BoilerplateSync.Apply(_root, plan, _ => { });

        File.ReadAllText(makefile).Should().Contain(include).And.EndWith(customInclude);
        File.Exists(Path.Combine(_root, newTarget)).Should().BeTrue();
        BoilerplateSync.Plan(_root, paths).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlanAndApply_OmitUnselectedOrPreservedMissingTargets(bool preserve)
    {
        const string target = "scripts/make/targets/container.mk";
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "Makefile" });
        if (preserve)
        {
            File.WriteAllText(Path.Combine(_root, AutomationPreferences.FileName),
                """{ "boilerplate": { "preserve": ["scripts/make/targets/container.mk"] } }""");
        }

        var paths = preserve ? new[] { "Makefile", target } : ["Makefile"];
        var plan = BoilerplateSync.Plan(_root, paths);
        plan.Should().NotContain(change => change.IsWritable);
        BoilerplateSync.Apply(_root, plan, _ => { });

        File.ReadAllText(Path.Combine(_root, "Makefile")).Should().NotContain("/targets/container.mk");
        File.Exists(Path.Combine(_root, target)).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apply_DoesNotPublishTheMakefileWhenCreatingAnIncludedTargetFails(bool existingMakefile)
    {
        const string target = "scripts/make/targets/container.mk";
        var makefile = Path.Combine(_root, "Makefile");
        string? original = null;
        if (existingMakefile)
        {
            SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "Makefile" });
            original = File.ReadAllText(makefile);
        }

        var plan = BoilerplateSync.Plan(_root, ["Makefile", target]);
        var targetParent = Path.Combine(_root, MakeTargetFiles.Folder);
        Directory.CreateDirectory(Path.GetDirectoryName(targetParent)!);
        File.WriteAllText(targetParent, "blocks target creation");
        var apply = () => BoilerplateSync.Apply(_root, plan, _ => { });

        apply.Should().Throw<IOException>();
        (File.Exists(makefile) ? File.ReadAllText(makefile) : null).Should().Be(original);
    }

    [Fact]
    public void Plan_NeverWritesPreservedFilesOrFolders()
    {
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "Makefile" });
        var makefile = Path.Combine(_root, "Makefile");
        var stale = File.ReadAllText(makefile).Replace("# <<< anarchy-toolkit", "stale: ;\n# <<< anarchy-toolkit", StringComparison.Ordinal);
        File.WriteAllText(makefile, stale);
        File.WriteAllText(Path.Combine(_root, AutomationPreferences.FileName),
            """{ "boilerplate": { "preserve": ["./Makefile", "scripts\\console\\"] } }""");

        var plan = BoilerplateSync.Plan(_root, ["Makefile", "scripts/console"]);

        plan.Should().OnlyContain(change => change.Kind == BoilerplateSync.ChangeKind.Preserved && !change.IsWritable)
            .And.Contain(change => change.Path == "Makefile")
            .And.Contain(change => change.Path.StartsWith("scripts/console/", StringComparison.Ordinal));
        BoilerplateSync.Apply(_root, plan, _ => { });
        File.ReadAllText(makefile).Should().Be(stale);
        Directory.Exists(Path.Combine(_root, "scripts", "console")).Should().BeFalse();
    }

    [Fact]
    public void Plan_PreservesTheFilesSavedPresetsOverwrite()
    {
        var preset = Path.Combine(_root, "acme");
        Directory.CreateDirectory(preset);
        File.WriteAllText(Path.Combine(preset, "anarchy-preset.json"),
            """{ "id": "Acme", "boilerplate": [{ "source": "banner.sh", "target": "scripts/console/banner.sh", "overwrite": true }] }""");
        File.WriteAllText(Path.Combine(preset, "banner.sh"), "echo acme");
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "scripts/console" });
        var banner = Path.Combine(_root, "scripts", "console", "banner.sh");
        File.WriteAllText(banner, "echo acme");
        File.WriteAllText(Path.Combine(_root, AutomationPreferences.FileName), """{ "presets": ["acme"] }""");

        var plan = BoilerplateSync.Plan(_root, ["scripts/console"]);

        plan.Should().ContainSingle(change => change.Path == "scripts/console/banner.sh")
            .Which.Kind.Should().Be(BoilerplateSync.ChangeKind.Preserved);
        BoilerplateSync.Apply(_root, plan, _ => { });
        File.ReadAllText(banner).Should().Be("echo acme");
    }

    [Fact]
    public void Plan_LeavesOutMissingFilesOnlyAPreservedFileUses()
    {
        SolutionScaffolder.Create(_root, null, new ScaffoldOptions { Items = "scripts/console" });
        var compact = Path.Combine(_root, "scripts", "console", "banner-compact.sh");
        File.Delete(Path.Combine(_root, "scripts", "console", "banner-wide.sh"));
        File.WriteAllText(compact, File.ReadAllText(compact).Replace("# <<< anarchy-toolkit", "echo stale\n# <<< anarchy-toolkit", StringComparison.Ordinal));

        Kinds()["scripts/console/banner-wide.sh"].Should().Be(BoilerplateSync.ChangeKind.Create);

        File.WriteAllText(Path.Combine(_root, AutomationPreferences.FileName),
            """{ "boilerplate": { "preserve": ["scripts/console/banner.sh"] } }""");

        Kinds()["scripts/console/banner-wide.sh"].Should().Be(BoilerplateSync.ChangeKind.Preserved);
        Kinds()["scripts/console/banner-compact.sh"].Should().Be(BoilerplateSync.ChangeKind.UpdateBlock);
        BoilerplateSync.Plan(_root, ["scripts/console"]).Single(change => change.Path == "scripts/console/banner-wide.sh")
            .Note.Should().Contain("scripts/console/banner.sh");

        Dictionary<string, BoilerplateSync.ChangeKind> Kinds() =>
            BoilerplateSync.Plan(_root, ["scripts/console"]).ToDictionary(change => change.Path, change => change.Kind);
    }

    [Fact]
    public void UnusedCompanions_MatchTheScriptsThePackagedFilesCall()
    {
        var unused = BoilerplateCatalog.UnusedCompanions(_ => true);
        var scripts = BoilerplateCatalog.List().Where(path => path.StartsWith("scripts/", StringComparison.Ordinal) || path == "Makefile").ToArray();

        unused.Keys.Should().BeEquivalentTo(scripts.Where(path => path.StartsWith("scripts/console/banner-", StringComparison.Ordinal)));
        foreach (var (companion, users) in unused)
        {
            scripts.Where(path => path != companion && BoilerplateCatalog.Read(path)!.Contains(Path.GetFileName(companion), StringComparison.Ordinal))
                .Should().BeEquivalentTo(users);
        }
    }
}
