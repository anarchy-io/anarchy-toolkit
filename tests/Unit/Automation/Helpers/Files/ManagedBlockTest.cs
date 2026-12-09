using Anarchy.Toolkit.Automation.Helpers.Files;
using AwesomeAssertions;
using System.Runtime.CompilerServices;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Helpers.Files;

public class ManagedBlockTest
{
    private const string Packaged = "# >>> anarchy-toolkit: managed >>>\n# Build\nbin/\nobj/\n# <<< anarchy-toolkit <<<\n";

    [Fact]
    public void MergeManagedBlock_GivenNoBlock_PlacesGitIgnoreBlockBeforeExistingOverrides()
    {
        var merged = FileHelper.MergeManagedBlock("bin/\nmine/\n", Packaged,
            skipExistingLines: true, placeBlockFirst: true);

        merged.Should().Be("# >>> anarchy-toolkit: managed >>>\n# Build\nobj/\n# <<< anarchy-toolkit <<<\n\nbin/\nmine/\n");
        FileHelper.MergeManagedBlock(merged, Packaged, skipExistingLines: true, placeBlockFirst: true).Should().BeSameAs(merged);
    }

    [Fact]
    public void MergeManagedBlock_GivenOutdatedBlock_ReplacesOnlyTheBlock()
    {
        const string existing = "top\n# >>> anarchy-toolkit: old >>>\nold/\n# <<< anarchy-toolkit <<<\n\n# Project\nmine/\n";

        FileHelper.MergeManagedBlock(existing, Packaged, skipExistingLines: true)
            .Should().Be("top\n# >>> anarchy-toolkit: managed >>>\n# Build\nbin/\nobj/\n# <<< anarchy-toolkit <<<\n\n# Project\nmine/\n");
    }

    [Fact]
    public void MergeManagedBlock_GivenUnmarkedPackagedText_WrapsItAndKeepsRepeatedLines()
    {
        var merged = FileHelper.MergeManagedBlock("[*]\nindent_size = 8\r\n", "[*]\nindent_size = 4\n", skipExistingLines: false);

        merged.Should().StartWith("[*]\r\nindent_size = 8\r\n\r\n# >>> anarchy-toolkit")
            .And.EndWith("[*]\r\nindent_size = 4\r\n# <<< anarchy-toolkit <<<\r\n");
    }

    [Fact]
    public void MergeManagedBlock_EditorConfigPlacesTheRootBlockBeforeProjectOverrides()
    {
        const string existing = "[*.cs]\nindent_size = 8\nroot = true\n";
        const string packaged = "# >>> anarchy-toolkit: managed >>>\nroot = true\n[*]\nindent_size = 4\n# <<< anarchy-toolkit <<<\n";

        var merged = FileHelper.MergeManagedBlock(existing, packaged, skipExistingLines: false, placeBlockFirst: true);

        merged.Should().StartWith("# >>> anarchy-toolkit: managed >>>\nroot = true\n[*]\nindent_size = 4\n# <<< anarchy-toolkit <<<\n\n[*.cs]")
            .And.Contain("[*.cs]\nindent_size = 8")
            .And.NotContain("root = true\n[*.cs]");
        merged.Split("root = true", StringSplitOptions.None).Should().HaveCount(2);
        FileHelper.MergeManagedBlock(merged, packaged, skipExistingLines: false, placeBlockFirst: true).Should().Be(merged);
    }

    [Fact]
    public void MergeManagedBlock_EditorConfigReplacesAndMovesAnExistingBlockBeforeOverrides()
    {
        const string existing = "[*]\nindent_size = 8\n\n# >>> anarchy-toolkit: old >>>\nroot = false\n[*]\nindent_size = 4\n# <<< anarchy-toolkit <<<\n";
        const string packaged = "# >>> anarchy-toolkit: managed >>>\nroot = true\n[*]\nindent_size = 2\n# <<< anarchy-toolkit <<<\n";

        var merged = FileHelper.MergeManagedBlock(existing, packaged, skipExistingLines: false, placeBlockFirst: true);

        merged.Should().StartWith("# >>> anarchy-toolkit: managed >>>\nroot = true\n[*]\nindent_size = 2\n# <<< anarchy-toolkit <<<\n\n[*]\nindent_size = 8\n");
        merged.Split(FileHelper.ManagedBlockBegin, StringSplitOptions.None).Should().HaveCount(2);
        merged.Should().NotContain("root = false");
    }

    [Fact]
    public void MergeManagedBlock_GitIgnoreRemovesAnEmptyHeadingAfterDroppingDuplicateRules()
    {
        const string existing = "bin/\n";
        const string packaged = "# >>> anarchy-toolkit: managed >>>\n# Duplicate output\nbin/\n# Build output\nobj/\n# <<< anarchy-toolkit <<<\n";

        var merged = FileHelper.MergeManagedBlock(existing, packaged, skipExistingLines: true, placeBlockFirst: true);

        merged.Should().Contain("bin/\n").And.NotContain("# Duplicate output").And.Contain("# Build output\nobj/");
        FileHelper.MergeManagedBlock(merged, packaged, skipExistingLines: true).Should().Be(merged);
    }

    [Fact]
    public void MergeManagedBlock_GitIgnoreKeepsProjectExceptionsAfterPackagedRules()
    {
        const string existing = "!important.txt\n";
        const string packaged = "# >>> anarchy-toolkit: managed >>>\n*.txt\n# <<< anarchy-toolkit <<<\n";

        var merged = FileHelper.MergeManagedBlock(existing, packaged, skipExistingLines: true, placeBlockFirst: true);

        merged.IndexOf("*.txt", StringComparison.Ordinal).Should().BeLessThan(merged.IndexOf("!important.txt", StringComparison.Ordinal));
        FileHelper.MergeManagedBlock(merged, packaged, skipExistingLines: true, placeBlockFirst: true).Should().Be(merged);
    }

    [Theory]
    [InlineData(".gitignore")]
    [InlineData(".editorconfig")]
    public void RepositorySettings_StartWithThePackagedBlock(string file)
    {
        var root = RepositoryRoot();
        var packaged = File.ReadAllText(Path.Combine(root, "src", "Automation", "Boilerplate", file)).ReplaceLineEndings("\n");

        packaged.Should().StartWith(FileHelper.ManagedBlockBegin).And.EndWith(FileHelper.ManagedBlockEnd + " <<<\n");
        File.ReadAllText(Path.Combine(root, file)).ReplaceLineEndings("\n").Should().StartWith(packaged);
        FileHelper.MergeManagedBlock(File.ReadAllText(Path.Combine(root, file)), packaged,
                skipExistingLines: file == ".gitignore", placeBlockFirst: file is ".gitignore" or ".editorconfig")
            .Should().Be(File.ReadAllText(Path.Combine(root, file)));
    }

    [Fact]
    public void PackagedGitignore_HasNoProjectSpecificEntries() =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Automation", "Boilerplate", ".gitignore"))
            .Should().NotContain("launchSettings").And.NotContain("cdk").And.NotContain("Lambda");

    private static string RepositoryRoot([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "..", "..", ".."));

    [Fact]
    public void ManagedFiles_KnowsEveryManagedKindAndItsSyntax()
    {
        ManagedFiles.Find("Makefile")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find("scripts/make/targets/agents.mk")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find(@"scripts\build.anarchy.sh")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find("nuget.config")!.Syntax.Should().Be(ManagedBlockSyntax.Xml);
        ManagedFiles.Find("scripts/console/title.sh")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find("scripts/bootstrap/install-sdk.sh")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find("scripts/make/help.sh")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find("scripts/build.anarchy.ps1")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find("scripts/shared/colors.env")!.Syntax.Should().Be(ManagedBlockSyntax.Hash);
        ManagedFiles.Find(".gitattributes")!.AdoptUnmarked.Should().BeTrue();
        ManagedFiles.Find("SonarLint.xml")!.Syntax.Should().Be(ManagedBlockSyntax.Xml);
        ManagedFiles.Find("global.json").Should().BeNull();
    }

    [Fact]
    public void TryMerge_Makefile_ReplacesTheBlockInPlaceAndKeepsTheSolutionsTargets()
    {
        const string packaged = "# >>> anarchy-toolkit: managed >>>\nbuild:\n\tdotnet build\n# <<< anarchy-toolkit <<<\n";
        const string existing = "include extra.mk\n# >>> anarchy-toolkit: managed >>>\nbuild:\n\told\n# <<< anarchy-toolkit <<<\n\nmine:\n\techo mine\n";

        var merged = ManagedFiles.TryMerge("Makefile", existing, packaged);

        merged.Should().Be("include extra.mk\n# >>> anarchy-toolkit: managed >>>\nbuild:\n\tdotnet build\n# <<< anarchy-toolkit <<<\n\nmine:\n\techo mine\n");
        ManagedFiles.TryMerge("Makefile", merged, packaged).Should().BeSameAs(merged);
    }

    [Fact]
    public void TryMerge_ScriptKeepsItsShebangFirst()
    {
        const string packaged = "#!/usr/bin/env bash\n# >>> anarchy-toolkit: managed >>>\necho new\n# <<< anarchy-toolkit <<<\n";
        const string existing = "#!/usr/bin/env bash\n# >>> anarchy-toolkit: managed >>>\necho old\n# <<< anarchy-toolkit <<<\necho mine\n";

        ManagedFiles.TryMerge("scripts/build.anarchy.sh", existing, packaged)
            .Should().Be("#!/usr/bin/env bash\n# >>> anarchy-toolkit: managed >>>\necho new\n# <<< anarchy-toolkit <<<\necho mine\n");
    }

    [Fact]
    public void TryMerge_NuGetConfig_UsesXmlMarkersAndKeepsSourcesOutsideTheBlock()
    {
        const string packaged = "<configuration>\n  <!-- >>> anarchy-toolkit: managed >>> -->\n  <packageSources><add key=\"nuget.org\" value=\"v3\" /></packageSources>\n  <!-- <<< anarchy-toolkit <<< -->\n</configuration>\n";
        const string existing = "<configuration>\n  <!-- >>> anarchy-toolkit: managed >>> -->\n  <packageSources />\n  <!-- <<< anarchy-toolkit <<< -->\n  <config><add key=\"mine\" value=\"1\" /></config>\n</configuration>\n";

        var merged = ManagedFiles.TryMerge("nuget.config", existing, packaged)!;

        merged.Should().Contain("<add key=\"nuget.org\"").And.Contain("<add key=\"mine\"").And.NotContain("<packageSources />");
        merged.Should().EndWith("</configuration>\n");
        System.Xml.Linq.XDocument.Parse(merged).Root!.Name.LocalName.Should().Be("configuration");
    }

    [Theory]
    [InlineData("Makefile", "build:\n\tmine\n")]
    [InlineData("nuget.config", "<configuration />\n")]
    [InlineData("scripts/build.anarchy.sh", "#!/bin/sh\necho mine\n")]
    public void TryMerge_ChangedFileWithoutABlock_CannotBeMerged(string path, string existing)
    {
        ManagedFiles.TryMerge(path, existing, "# >>> anarchy-toolkit: managed >>>\nnew\n# <<< anarchy-toolkit <<<\n").Should().BeNull();
    }

    [Theory]
    [InlineData("scripts/console/title.sh", "#!/usr/bin/env bash")]
    [InlineData("scripts/bootstrap/install-sdk.sh", "#!/usr/bin/env bash")]
    [InlineData("scripts/build.anarchy.ps1", "#!/usr/bin/env pwsh")]
    public void TryMerge_NestedScriptKeepsItsShebangFirstAndTheSolutionsLines(string path, string shebang)
    {
        var packaged = $"{shebang}\n# >>> anarchy-toolkit: managed >>>\necho new\n# <<< anarchy-toolkit <<<\n";
        var existing = $"{shebang}\n# >>> anarchy-toolkit: managed >>>\necho old\n# <<< anarchy-toolkit <<<\necho mine\n";

        ManagedFiles.TryMerge(path, existing, packaged)
            .Should().Be($"{shebang}\n# >>> anarchy-toolkit: managed >>>\necho new\n# <<< anarchy-toolkit <<<\necho mine\n");
    }

    [Fact]
    public void TryMerge_ColorsEnv_KeepsTheSolutionsVariablesOutsideTheBlock()
    {
        const string packaged = "# >>> anarchy-toolkit: managed >>>\nCL_RED='new'\n# <<< anarchy-toolkit <<<\n";
        const string existing = "# >>> anarchy-toolkit: managed >>>\nCL_RED='old'\n# <<< anarchy-toolkit <<<\nMY_COLOR='mine'\n";

        ManagedFiles.TryMerge("scripts/shared/colors.env", existing, packaged)
            .Should().Be("# >>> anarchy-toolkit: managed >>>\nCL_RED='new'\n# <<< anarchy-toolkit <<<\nMY_COLOR='mine'\n");
    }

    [Fact]
    public void TryMerge_GitAttributes_AdoptsAnUnmarkedFileWithTheBlockFirst()
    {
        const string packaged = "# >>> anarchy-toolkit: managed >>>\n* text=auto eol=lf\n# <<< anarchy-toolkit <<<\n";

        var merged = ManagedFiles.TryMerge(".gitattributes", "*.png binary\n", packaged);

        merged.Should().Be("# >>> anarchy-toolkit: managed >>>\n* text=auto eol=lf\n# <<< anarchy-toolkit <<<\n\n*.png binary\n");
        ManagedFiles.TryMerge(".gitattributes", merged!, packaged).Should().BeSameAs(merged);
    }

    [Fact]
    public void TryMerge_SonarLint_KeepsTheDeclarationRootAndTheSolutionsRules()
    {
        const string packaged = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<AnalysisInput>\n  <!-- >>> anarchy-toolkit: managed >>> -->\n  <Rules><Rule><Key>S1</Key></Rule></Rules>\n  <!-- <<< anarchy-toolkit <<< -->\n</AnalysisInput>\n";
        const string existing = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<AnalysisInput>\n  <!-- >>> anarchy-toolkit: managed >>> -->\n  <Rules />\n  <!-- <<< anarchy-toolkit <<< -->\n  <Settings><Setting><Key>mine</Key></Setting></Settings>\n</AnalysisInput>\n";

        var merged = ManagedFiles.TryMerge("SonarLint.xml", existing, packaged)!;

        merged.Should().StartWith("<?xml version=").And.Contain("<Key>S1</Key>").And.Contain("<Key>mine</Key>").And.NotContain("<Rules />");
        System.Xml.Linq.XDocument.Parse(merged).Root!.Name.LocalName.Should().Be("AnalysisInput");
    }

    [Fact]
    public void PackagedBoilerplate_EveryFileOutsideTheSkillsIsManagedAndHoldsABlock()
    {
        var files = Anarchy.Toolkit.Automation.Core.Service.BoilerplateCatalog.List()
            // Skills sync as whole folders; global.json cannot hold comment markers and has its own test-runner merge.
            .Where(path => !path.StartsWith(".agents/", StringComparison.Ordinal) && path != "global.json").ToArray();

        files.Should().NotBeEmpty();
        foreach (var path in files)
        {
            var rule = ManagedFiles.Find(path);
            rule.Should().NotBeNull($"{path} must match a managed-file rule");
            var text = Anarchy.Toolkit.Automation.Core.Service.BoilerplateCatalog.Read(path)!;
            FileHelper.HasManagedBlock(text, rule!.Syntax).Should().BeTrue($"{path} must hold a managed block");
            if (text.StartsWith("#!", StringComparison.Ordinal))
            {
                rule.Syntax.IsBegin(text.ReplaceLineEndings("\n").Split('\n')[1]).Should().BeTrue($"{path} keeps its shebang first, then the block");
            }
        }
    }
}
