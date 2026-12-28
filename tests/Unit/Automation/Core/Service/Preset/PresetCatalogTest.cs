using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Service.Preset;
using Anarchy.Toolkit.Automation.Core.Service.Preset.Exceptions;
using Anarchy.Toolkit.Automation.Helpers.Packages;
using AwesomeAssertions;
using System.Text.Json;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service.Preset;

public sealed class PresetCatalogTest : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "anarchy-preset-" + Guid.NewGuid().ToString("N"));

    public PresetCatalogTest() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void Load_ReadsAFolderAndAPackageFromTheGlobalPackagesFolder()
    {
        Write(Path.Combine(_root, "folder"), """{ "id": "Acme.Preset", "version": "1.0.0" }""");
        var packages = Path.Combine(_root, "packages");
        Write(Path.Combine(packages, "acme.preset", "1.2.0", "preset"), """{ "id": "Acme.Preset", "version": "1.2.0" }""");
        Write(Path.Combine(packages, "acme.preset", "1.10.0"), """{ "id": "Acme.Preset", "version": "1.10.0" }""");

        PresetCatalog.Load("folder", _root).Version.Should().Be("1.0.0");
        PresetCatalog.Load("Acme.Preset@1.2.0", _root, packages).Version.Should().Be("1.2.0");
        PresetCatalog.Load("Acme.Preset", _root, packages).Version.Should().Be("1.10.0", "the highest version wins");
        var missing = () => PresetCatalog.Load("Other.Preset", _root, packages);
        missing.Should().Throw<PresetNotFoundException>().WithMessage("*Other.Preset*");
        Write(Path.Combine(_root, "broken"), """{ "version": "1.0.0" }""");
        var broken = () => PresetCatalog.Load("broken", _root);
        broken.Should().Throw<InvalidPresetException>().WithMessage("*no id*");
    }

    [Fact]
    public void PreferencesAndExtras_MergeThePresetsInOrder()
    {
        Write(Path.Combine(_root, "base"), """
            {
              "id": "Base",
              "preferences": { "scaffolding": { "rootNamespace": "Acme.Orders" }, "workers": { "heartbeat": false } },
              "packages": { "all": [{ "id": "Acme.Telemetry", "version": "1.0.0" }], "api": [{ "id": "Acme.Web", "version": "2.0.0" }] },
              "modules": { "usings": ["Acme.Telemetry"], "lines": ["new ModuleAcmeTelemetry()"] },
              "build": { "baseType": "AcmeBuild", "interfaces": ["IContainerBuild"] }
            }
            """);
        Write(Path.Combine(_root, "team"), """
            {
              "id": "Team",
              "preferences": { "scaffolding": { "namespacePrefix": "Acme" }, "aws": { "parameterStorePaths": ["/orders"] } },
              "hostBuilderHooks": { "lines": ["AcmeEnvironments.Configure()"] },
              "build": { "interfaces": ["IAcmeBuild"] }
            }
            """);
        var presets = new[] { PresetCatalog.Load("base", _root), PresetCatalog.Load("team", _root) };

        var preferences = AutomationPreferences.Parse("{}").WithEdits(PresetCatalog.Preferences(presets));
        var extras = PresetCatalog.Extras(preferences, presets);
        var build = PresetCatalog.Build(presets);

        preferences.Get<string>(SolutionNamespace.RootPreference).Should().Be("Acme.Orders");
        SolutionNamespace.Resolve("Shop", preferences.Get<string>(SolutionNamespace.RootPreference),
            preferences.Get<string>(SolutionNamespace.PrefixPreference)).Should().Be("Acme.Acme.Orders");
        extras.Heartbeat.Should().BeFalse();
        extras.ParameterStorePaths.Should().Equal("/orders");
        extras.Modules.Lines.Should().Equal("new ModuleAcmeTelemetry()");
        extras.HostBuilderHooks.Lines.Should().Equal("AcmeEnvironments.Configure()");
        extras.PackagesFor(ApplicationKind.Api).Select(package => package.Id).Should().Equal("Acme.Telemetry", "Acme.Web");
        extras.PackagesFor(ApplicationKind.Job).Select(package => package.Id).Should().Equal("Acme.Telemetry");
        build.BaseType.Should().Be("AcmeBuild");
        build.Interfaces.Should().Equal("IContainerBuild", "IAcmeBuild");
    }

    [Fact]
    public void PresetsPreference_IsATopLevelList()
    {
        var preferences = AutomationPreferences.Parse("{}").WithPresets(["../presets/acme", "Acme.Preset@1.0.0"]);

        preferences.Get<string[]>(PresetCatalog.PresetsPreference).Should().Equal("../presets/acme", "Acme.Preset@1.0.0");
        AutomationPreferences.Keys.Should().Contain(["scaffolding.rootNamespace", "aws.parameterStorePaths", "workers.heartbeat"])
            .And.NotContain(key => key.StartsWith("presets", StringComparison.Ordinal));
        preferences.WithPresets([]).Saved.ContainsKey("presets").Should().BeFalse();
    }

    [Fact]
    public void NuGetConfigSources_AreWrittenInsideTheManagedBlockWithoutCredentials()
    {
        const string config = """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <!-- >>> anarchy-toolkit: managed >>> -->
              <packageSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="nuget.org">
                  <package pattern="*" />
                </packageSource>
              </packageSourceMapping>
              <!-- <<< anarchy-toolkit <<< -->
            </configuration>

            """;

        var updated = NuGetConfigSources.Add(config, [new PresetSource("acme", "https://nuget.acme.test/v3/index.json", ["Acme.*"])]);

        updated.Should().Contain("<add key=\"acme\" value=\"https://nuget.acme.test/v3/index.json\" />")
            .And.Contain("<packageSource key=\"acme\"><package pattern=\"Acme.*\" /></packageSource>")
            .And.NotContainAny("password", "Password", "packageSourceCredentials");
        updated.IndexOf("acme", StringComparison.Ordinal).Should().BeLessThan(updated.IndexOf("<<< anarchy-toolkit", StringComparison.Ordinal));
        NuGetConfigSources.Add(updated, [new PresetSource("acme", "https://nuget.acme.test/v3/index.json", ["Acme.*"])])
            .Split("key=\"acme\"").Should().HaveCount(3, "a source and its mapping are added once");
    }

    [Fact]
    public void CopyFiles_OverwritesOnlyTheFilesMarkedToOverwrite()
    {
        var preset = Path.Combine(_root, "overrides");
        Write(preset, """
            { "id": "Overrides", "boilerplate": [
              { "source": "banner.sh", "target": "scripts/console/banner.sh", "overwrite": true },
              { "source": "other.sh", "target": "scripts/console/other.sh" }] }
            """);
        File.WriteAllText(Path.Combine(preset, "banner.sh"), "echo acme");
        File.WriteAllText(Path.Combine(preset, "other.sh"), "echo acme");
        var solution = Path.Combine(_root, "overridden");
        Directory.CreateDirectory(Path.Combine(solution, "scripts", "console"));
        File.WriteAllText(Path.Combine(solution, "scripts", "console", "banner.sh"), "echo toolkit");
        File.WriteAllText(Path.Combine(solution, "scripts", "console", "other.sh"), "echo toolkit");
        var manifests = new[] { PresetCatalog.Load("overrides", _root) };

        PresetCatalog.CopyFiles(solution, manifests);

        File.ReadAllText(Path.Combine(solution, "scripts", "console", "banner.sh")).Should().Be("echo acme");
        File.ReadAllText(Path.Combine(solution, "scripts", "console", "other.sh")).Should().Be("echo toolkit");
        PresetCatalog.OverwrittenFiles(manifests).Should().Equal("scripts/console/banner.sh");
    }

    [Fact]
    public void CopyFiles_RelativeSegmentsInsideRoot_AreStillAllowed()
    {
        var preset = Path.Combine(_root, "safe-relative");
        Directory.CreateDirectory(Path.Combine(preset, "files"));
        File.WriteAllText(Path.Combine(preset, "files", "banner.sh"), "echo safe");
        WriteBoilerplatePreset(preset, "Safe.Relative", "./files/../files/banner.sh", "./scripts/../scripts/console/banner.sh");
        var solution = Path.Combine(_root, "safe-relative-solution");

        PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("safe-relative", _root)]);

        File.ReadAllText(Path.Combine(solution, "scripts", "console", "banner.sh")).Should().Be("echo safe");
    }

    [Fact]
    public void CopyFiles_RejectsATargetEscapingToASiblingPrefix()
    {
        var preset = Path.Combine(_root, "sibling-prefix");
        Directory.CreateDirectory(preset);
        File.WriteAllText(Path.Combine(preset, "banner.sh"), "echo safe");
        WriteBoilerplatePreset(preset, "Sibling.Prefix", "banner.sh", "../shop-secrets/banner.sh");
        var solution = Path.Combine(_root, "shop");
        var escapedTarget = Path.Combine(_root, "shop-secrets", "banner.sh");

        var act = () => PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("sibling-prefix", _root)]);

        act.Should().Throw<InvalidPresetException>().WithMessage("*outside the solution*");
        File.Exists(escapedTarget).Should().BeFalse();
    }

    [Fact]
    public void CopyFiles_RejectsARootedTargetOutsideTheSolution()
    {
        var preset = Path.Combine(_root, "rooted-target");
        Directory.CreateDirectory(preset);
        File.WriteAllText(Path.Combine(preset, "banner.sh"), "echo safe");
        var escapedTarget = Path.Combine(_root, "outside-rooted", "banner.sh");
        WriteBoilerplatePreset(preset, "Rooted.Target", "banner.sh", escapedTarget);
        var solution = Path.Combine(_root, "rooted-target-solution");

        var act = () => PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("rooted-target", _root)]);

        act.Should().Throw<InvalidPresetException>().WithMessage("*outside the solution*");
        File.Exists(escapedTarget).Should().BeFalse();
    }

    [Fact]
    public void CopyFiles_RejectsASourceEscapingThePresetWithTraversal()
    {
        var shared = Path.Combine(_root, "shared");
        Directory.CreateDirectory(shared);
        File.WriteAllText(Path.Combine(shared, "banner.sh"), "echo shared");
        var preset = Path.Combine(_root, "source-traversal");
        WriteBoilerplatePreset(preset, "Source.Traversal", "../shared/banner.sh", "scripts/banner.sh");
        var solution = Path.Combine(_root, "source-traversal-solution");

        var act = () => PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("source-traversal", _root)]);

        act.Should().Throw<InvalidPresetException>().WithMessage("*outside the preset*");
        File.Exists(Path.Combine(solution, "scripts", "banner.sh")).Should().BeFalse();
    }

    [Fact]
    public void CopyFiles_RejectsARootedSourceOutsideThePreset()
    {
        var external = Path.Combine(_root, "external-source");
        Directory.CreateDirectory(external);
        var source = Path.Combine(external, "banner.sh");
        File.WriteAllText(source, "echo external");
        var preset = Path.Combine(_root, "rooted-source");
        WriteBoilerplatePreset(preset, "Rooted.Source", source, "scripts/banner.sh");
        var solution = Path.Combine(_root, "rooted-source-solution");

        var act = () => PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("rooted-source", _root)]);

        act.Should().Throw<InvalidPresetException>().WithMessage("*outside the preset*");
        File.Exists(Path.Combine(solution, "scripts", "banner.sh")).Should().BeFalse();
    }

    [Fact]
    public void CopyFiles_RejectsASymlinkedTargetComponentEscapingTheSolution()
    {
        var preset = Path.Combine(_root, "symlink-target");
        Directory.CreateDirectory(preset);
        File.WriteAllText(Path.Combine(preset, "banner.sh"), "echo safe");
        WriteBoilerplatePreset(preset, "Symlink.Target", "banner.sh", "linked/banner.sh");
        var solution = Path.Combine(_root, "symlink-target-solution");
        Directory.CreateDirectory(solution);
        var outside = Directory.CreateDirectory(Path.Combine(_root, "outside-target")).FullName;
        CreateDirectorySymlinkOrSkip(Path.Combine(solution, "linked"), outside);

        var act = () => PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("symlink-target", _root)]);

        act.Should().Throw<InvalidPresetException>().WithMessage("*outside the solution*");
        File.Exists(Path.Combine(outside, "banner.sh")).Should().BeFalse();
    }

    [Fact]
    public void CopyFiles_RejectsASymlinkedSourceComponentEscapingThePreset()
    {
        var outside = Directory.CreateDirectory(Path.Combine(_root, "outside-source")).FullName;
        File.WriteAllText(Path.Combine(outside, "banner.sh"), "echo outside");
        var preset = Path.Combine(_root, "symlink-source");
        Directory.CreateDirectory(preset);
        CreateDirectorySymlinkOrSkip(Path.Combine(preset, "linked"), outside);
        WriteBoilerplatePreset(preset, "Symlink.Source", "linked/banner.sh", "scripts/banner.sh");
        var solution = Path.Combine(_root, "symlink-source-solution");

        var act = () => PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("symlink-source", _root)]);

        act.Should().Throw<InvalidPresetException>().WithMessage("*outside the preset*");
        File.Exists(Path.Combine(solution, "scripts", "banner.sh")).Should().BeFalse();
    }

    [Fact]
    public void CopyFiles_RejectsASourceWhoseLinksFormACycle()
    {
        var preset = Path.Combine(_root, "cyclic-source");
        Directory.CreateDirectory(preset);
        CreateDirectorySymlinkOrSkip(Path.Combine(preset, "linked"), Path.Combine("linked", "child"));
        WriteBoilerplatePreset(preset, "Cyclic.Source", "linked/banner.sh", "scripts/banner.sh");
        var solution = Path.Combine(_root, "cyclic-source-solution");

        var act = () => PresetCatalog.CopyFiles(solution, [PresetCatalog.Load("cyclic-source", _root)]);

        act.Should().Throw<InvalidPresetException>().WithMessage("*linked/banner.sh cannot be resolved*")
            .WithInnerException<IOException>();
        Directory.Exists(solution).Should().BeFalse();
    }

    [Fact]
    public void Preserved_AddsOnlyTheEntriesTheSolutionDoesNotListYet()
    {
        Write(Path.Combine(_root, "keep"), """{ "id": "Keep", "preserve": ["Makefile", "scripts/console/banner.sh", "scripts/ci/"] }""");
        var manifests = new[] { PresetCatalog.Load("keep", _root) };

        PresetCatalog.Preserved(["./Makefile"], manifests).Should().Equal("./Makefile", "scripts/console/banner.sh", "scripts/ci/");
        PresetCatalog.Preserved(["Makefile", "scripts\\console\\banner.sh", "scripts/ci/"], manifests).Should().BeNull();
        PresetCatalog.Preserved(null, manifests).Should().HaveCount(3);
    }

    [Fact]
    public void CopyFiles_AndInstallSkills_KeepWhatExists()
    {
        var preset = Path.Combine(_root, "files");
        Write(preset, """
            { "id": "Files", "boilerplate": [{ "source": "files/Module.cs", "target": "src/Library/Bootstrap/Module.cs" }], "skills": "skills" }
            """);
        Directory.CreateDirectory(Path.Combine(preset, "files"));
        File.WriteAllText(Path.Combine(preset, "files", "Module.cs"), "// preset");
        Directory.CreateDirectory(Path.Combine(preset, "skills", "acme-deploy"));
        File.WriteAllText(Path.Combine(preset, "skills", "acme-deploy", "SKILL.md"), "---\nname: acme-deploy\n---\n");
        var solution = Path.Combine(_root, "solution");
        var manifests = new[] { PresetCatalog.Load("files", _root) };

        PresetCatalog.CopyFiles(solution, manifests);
        PresetCatalog.InstallSkills(Path.Combine(solution, ".agents", "skills"), manifests);
        File.WriteAllText(Path.Combine(solution, "src", "Library", "Bootstrap", "Module.cs"), "// mine");
        PresetCatalog.CopyFiles(solution, manifests);

        File.ReadAllText(Path.Combine(solution, "src", "Library", "Bootstrap", "Module.cs")).Should().Be("// mine");
        File.Exists(Path.Combine(solution, ".agents", "skills", "acme-deploy", "SKILL.md")).Should().BeTrue();
    }

    [Fact]
    public void InstallSkills_RejectsASourceOutsideThePreset()
    {
        var preset = Path.Combine(_root, "preset-with-skills");
        var outside = Directory.CreateDirectory(Path.Combine(_root, "other-skills", "example")).FullName;
        File.WriteAllText(Path.Combine(outside, "SKILL.md"), "example");
        Write(preset, """{ "id": "Preset.WithSkills", "skills": "../other-skills" }""");
        var target = Path.Combine(_root, "installed");

        var install = () => PresetCatalog.InstallSkills(target, [PresetCatalog.Load(preset, _root)]);

        install.Should().Throw<InvalidPresetException>().WithMessage("*outside the preset*");
        Directory.Exists(target).Should().BeFalse();
    }

    [Fact]
    public void InstallSkills_RejectsALinkedSkillDirectoryOutsideThePreset()
    {
        var preset = Path.Combine(_root, "preset-with-link");
        var skills = Directory.CreateDirectory(Path.Combine(preset, "skills")).FullName;
        var outside = Directory.CreateDirectory(Path.Combine(_root, "other-skill")).FullName;
        File.WriteAllText(Path.Combine(outside, "SKILL.md"), "example");
        CreateDirectorySymlinkOrSkip(Path.Combine(skills, "example"), outside);
        Write(preset, """{ "id": "Preset.WithLink", "skills": "skills" }""");
        var target = Path.Combine(_root, "installed");

        var install = () => PresetCatalog.InstallSkills(target, [PresetCatalog.Load(preset, _root)]);

        install.Should().Throw<InvalidPresetException>().WithMessage("*outside the preset's skills directory*");
        Directory.Exists(target).Should().BeFalse();
    }

    [Fact]
    public void InstallSkills_RejectsASkillWhoseLinksFormACycle()
    {
        var preset = Path.Combine(_root, "preset-with-cycle");
        var skill = Directory.CreateDirectory(Path.Combine(preset, "skills", "example")).FullName;
        File.WriteAllText(Path.Combine(skill, "SKILL.md"), "example");
        CreateDirectorySymlinkOrSkip(Path.Combine(skill, "linked"), Path.Combine("linked", "child"));
        Write(preset, """{ "id": "Preset.WithCycle", "skills": "skills" }""");
        var target = Path.Combine(_root, "installed");

        var install = () => PresetCatalog.InstallSkills(target, [PresetCatalog.Load(preset, _root)]);

        install.Should().Throw<InvalidPresetException>().WithMessage("*cannot be resolved inside the preset's skills directory*")
            .WithInnerException<IOException>();
        Directory.Exists(target).Should().BeFalse();
    }

    private static void Write(string directory, string manifest)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, PresetManifest.FileName), manifest);
    }

    private static void WriteBoilerplatePreset(string directory, string id, string source, string target, bool overwrite = false) =>
        Write(directory, JsonSerializer.Serialize(new {
            id,
            boilerplate = new[]
            {
                new { source, target, overwrite }
            }
        }));

    private static void CreateDirectorySymlinkOrSkip(string path, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(path, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip("Symbolic links cannot be created here: " + exception.Message);
        }
    }
}
