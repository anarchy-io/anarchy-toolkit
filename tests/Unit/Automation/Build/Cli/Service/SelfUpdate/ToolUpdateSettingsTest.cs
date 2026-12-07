using Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;
using AwesomeAssertions;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Service.SelfUpdate;

public sealed class ToolUpdateSettingsTest : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("anarchy-settings-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void DefaultPath_UsesDotnetCliHome()
    {
        ToolUpdateSettings.DefaultPath(new Dictionary<string, string?> { ["DOTNET_CLI_HOME"] = _directory })
            .Should().Be(Path.Combine(_directory, ".dotnet", "anarchy-toolkit", "settings.json"));
    }

    [Fact]
    public void ReadIgnoredVersion_MissingOrCorruptFileIsEmpty()
    {
        var path = Path.Combine(_directory, "settings.json");
        new ToolUpdateSettings(path).ReadIgnoredVersion().Should().BeNull();

        File.WriteAllText(path, "{ not json");
        new ToolUpdateSettings(path).ReadIgnoredVersion().Should().BeNull();
    }

    [Fact]
    public void SaveIgnoredVersion_CreatesDirectoriesAndPreservesUnknownProperties()
    {
        var path = Path.Combine(_directory, "nested", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """{ "other": 1, "update": { "keep": true } }""");
        var settings = new ToolUpdateSettings(path);

        settings.SaveIgnoredVersion("9.1.0");

        settings.ReadIgnoredVersion().Should().Be("9.1.0");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        json["other"]!.GetValue<int>().Should().Be(1);
        json["update"]!["keep"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void SaveIgnoredVersion_CreatesMissingDirectories()
    {
        var settings = new ToolUpdateSettings(Path.Combine(_directory, "a", "b", "settings.json"));

        settings.SaveIgnoredVersion("1.2.3");

        settings.ReadIgnoredVersion().Should().Be("1.2.3");
    }
}
