using System.Text.Json;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>
/// The tool's persisted update settings, stored following the dotnet CLI conventions in
/// <c>&lt;DOTNET_CLI_HOME or user profile&gt;/.dotnet/anarchy-toolkit/settings.json</c> as
/// <c>{ "update": { "ignoredVersion": "9.1.0" } }</c>. Unknown properties are preserved when saving.
/// </summary>
/// <param name="path">The settings file.</param>
public sealed class ToolUpdateSettings(string path)
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>The settings file.</summary>
    public string Path { get; } = path;

    /// <summary>Returns the default settings file for <paramref name="environment"/>.</summary>
    /// <param name="environment">The environment variables; <c>DOTNET_CLI_HOME</c> overrides the user profile.</param>
    /// <returns>The settings file path.</returns>
    public static string DefaultPath(IReadOnlyDictionary<string, string?> environment) =>
        System.IO.Path.Combine(CliHome(environment), ".dotnet", "anarchy-toolkit", "settings.json");

    /// <summary>Returns the dotnet CLI home: <c>DOTNET_CLI_HOME</c> when set, otherwise the user profile.</summary>
    /// <param name="environment">The environment variables.</param>
    /// <returns>The dotnet CLI home directory.</returns>
    public static string CliHome(IReadOnlyDictionary<string, string?> environment) =>
        environment.TryGetValue("DOTNET_CLI_HOME", out var home) && !string.IsNullOrWhiteSpace(home)
            ? home
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Reads the ignored version; a missing, unreadable or corrupt file reads as none.</summary>
    /// <returns>The ignored version, or <c>null</c>.</returns>
    public string? ReadIgnoredVersion()
    {
        try
        {
            return Load()?["update"]?["ignoredVersion"] is JsonValue value && value.TryGetValue<string>(out var version)
                ? version
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Saves <paramref name="version"/> as the ignored version, creating the directories as needed.</summary>
    /// <param name="version">The version to ignore.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file could not be written.</exception>
    public void SaveIgnoredVersion(string version)
    {
        JsonObject root;
        try
        {
            root = Load() as JsonObject ?? [];
        }
        catch (JsonException)
        {
            root = [];
        }

        if (root["update"] is not JsonObject update)
        {
            update = [];
            root["update"] = update;
        }

        update["ignoredVersion"] = version;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
        File.WriteAllText(Path, root.ToJsonString(WriteOptions));
    }

    private JsonNode? Load() => File.Exists(Path) ? JsonNode.Parse(File.ReadAllText(Path)) : null;
}
