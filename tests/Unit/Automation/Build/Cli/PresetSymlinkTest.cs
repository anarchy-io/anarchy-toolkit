using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;
using System.Runtime.CompilerServices;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli;

public sealed class PresetSymlinkTest
{
    [Fact]
    public void BootstrapThroughSymlink_ThenScaffoldFromPhysicalPath_FindsTheRelativePreset()
    {
        var temp = Directory.CreateTempSubdirectory("anarchy-preset-symlink-").FullName;
        try
        {
            var real = Directory.CreateDirectory(Path.Combine(temp, "real")).FullName;
            var link = Path.Combine(temp, "link");
            try
            {
                Directory.CreateSymbolicLink(link, real);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
            {
                Assert.Skip("Symbolic links cannot be created here: " + exception.Message);
            }

            CopyDirectory(PresetDirectory(), Path.Combine(real, "presets", "Sample"));
            var prompter = new ScriptedPrompter();
            new ToolApplication(prompter, ToolkitSolutionFixture.Versions, link)
                .Run(["bootstrap", "Shop", "--output", Path.Combine(link, "Shop"), "--no-tests", "--preset", Path.Combine(link, "presets", "Sample")], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));

            var physicalRoot = Path.Combine(real, "Shop");
            AutomationPreferences.Read(physicalRoot).Get<string[]>("presets").Should().Equal("../presets/Sample");
            new ToolApplication(prompter, ToolkitSolutionFixture.Versions, physicalRoot)
                .Run(["scaffold", "api", "Orders"], interactive: false)
                .Should().Be(0, string.Join("\n", prompter.Errors));
            File.Exists(Path.Combine(physicalRoot, "src", "Library", "Bootstrap", "Preset", "SamplePresetModule.cs")).Should().BeTrue();
        }
        finally
        {
            TestDirectory.Delete(temp);
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination);
        }
    }

    private static string PresetDirectory([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "..", "..", "EndToEnd", "Automation", "Build", "Cli", "Presets", "Sample"));
}
