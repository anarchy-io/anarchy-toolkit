using Anarchy.Toolkit.Automation.Build.Cli.Wizard;
using NuGet.Configuration;
using NuGet.Versioning;
using System.Collections;
using System.Reflection;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>
/// Checks whether a newer version of the tool is published and offers to update it. The check never breaks the
/// command: any failure is reported in one discreet line and the command continues.
/// </summary>
public sealed class ToolSelfUpdater
{
    /// <summary>Set to <c>1</c> or <c>true</c> to skip the check; the re-run after an update sets it.</summary>
    public const string NoUpdateCheckVariable = "ANARCHY_TOOLKIT_NO_UPDATE_CHECK";

    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(3);

    private readonly IToolVersionSource _source;
    private readonly IToolInstaller _installer;
    private readonly ToolUpdateSettings _settings;
    private readonly NuGetVersion _currentVersion;
    private readonly ToolInstallation _installation;
    private readonly IReadOnlyDictionary<string, string?> _environment;

    /// <summary>Creates an updater.</summary>
    /// <param name="source">Finds the latest published version.</param>
    /// <param name="installer">Updates and re-runs the tool.</param>
    /// <param name="settings">The persisted ignored version.</param>
    /// <param name="currentVersion">The running version.</param>
    /// <param name="installation">How the tool is installed.</param>
    /// <param name="environment">The environment variables; <c>null</c> for none.</param>
    public ToolSelfUpdater(
        IToolVersionSource source,
        IToolInstaller installer,
        ToolUpdateSettings settings,
        NuGetVersion currentVersion,
        ToolInstallation installation,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        _source = source;
        _installer = installer;
        _settings = settings;
        _currentVersion = currentVersion;
        _installation = installation;
        _environment = environment ?? new Dictionary<string, string?>();
    }

    /// <summary>
    /// Creates the production updater for <paramref name="workingDirectory"/>: the running assembly's version, the
    /// installation detected from <see cref="AppContext.BaseDirectory"/> and the directory's NuGet sources.
    /// </summary>
    /// <param name="workingDirectory">The directory the command runs in.</param>
    /// <returns>The updater.</returns>
    /// <remarks>NuGet settings are loaded lazily, so a broken NuGet configuration only surfaces from <see cref="Run"/>.</remarks>
    public static ToolSelfUpdater CreateDefault(string workingDirectory)
    {
        var environment = Environment.GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string?)e.Value, StringComparer.Ordinal);
        var informational = typeof(ToolSelfUpdater).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var current = NuGetVersion.TryParse(informational?.Split('+')[0], out var parsed)
            ? parsed
            : new NuGetVersion(0, 0, 0);
        var settings = new Lazy<ISettings>(() => Settings.LoadDefaultSettings(workingDirectory));
        return new ToolSelfUpdater(
            new LazyVersionSource(() => new NuGetToolVersionSource(settings.Value)),
            new DotNetToolInstaller(workingDirectory),
            new ToolUpdateSettings(ToolUpdateSettings.DefaultPath(environment)),
            current,
            DetectInstallation(settings, environment),
            environment);
    }

    /// <summary>Checks for a newer version and, depending on the user's choice, updates and re-runs the command.</summary>
    /// <param name="prompter">Shows messages and asks the user.</param>
    /// <param name="args">The command-line arguments, used to re-run the command.</param>
    /// <param name="interactive">Whether the user can be asked.</param>
    /// <returns><c>null</c> to continue running the command normally, or the exit code of the re-run command.</returns>
    public int? Run(IToolPrompter prompter, IReadOnlyList<string> args, bool interactive)
    {
        if (ShouldSkip())
        {
            return null;
        }

        NuGetVersion? latest;
        try
        {
            using var timeout = new CancellationTokenSource(LookupTimeout);
            latest = _source
                .GetLatestVersionAsync(ToolInstallation.PackageId, _currentVersion.IsPrerelease, timeout.Token)
                .GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            prompter.Info("Could not check for anarchy-toolkit updates: timed out.");
            return null;
        }
        catch (Exception exception)
        {
            prompter.Info($"Could not check for anarchy-toolkit updates: {ShortReason(exception)}");
            return null;
        }

        if (latest is null || latest <= _currentVersion || IsIgnored(latest))
        {
            return null;
        }

        var version = latest.ToNormalizedString();
        var command = _installation.UpdateCommand(version);
        if (!interactive)
        {
            prompter.Info($"anarchy-toolkit {version} is available (current {_currentVersion}). Update with: {command}");
            return null;
        }

        prompter.Info($"anarchy-toolkit {version} is available (current {_currentVersion}).");
        var choice = prompter.SelectOne(
            "Update anarchy-toolkit now?",
            [ToolUpdateChoice.Update, ToolUpdateChoice.NotNow, ToolUpdateChoice.Ignore],
            Label);
        return choice switch
        {
            ToolUpdateChoice.Update => Update(prompter, args, version, command),
            ToolUpdateChoice.Ignore => Ignore(prompter, version),
            _ => null
        };
    }

    private bool ShouldSkip() =>
        _installation.Kind == ToolInstallationKind.Unknown
        || IsTruthy(NoUpdateCheckVariable)
        || IsTruthy("CI")
        || IsSet("TF_BUILD")
        || IsSet("GITHUB_ACTIONS");

    private bool IsTruthy(string name) =>
        _environment.TryGetValue(name, out var value)
        && (value?.Trim() is "1" || string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase));

    private bool IsSet(string name) =>
        _environment.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value);

    private bool IsIgnored(NuGetVersion latest) =>
        NuGetVersion.TryParse(_settings.ReadIgnoredVersion(), out var ignored) && ignored == latest;

    private int? Update(IToolPrompter prompter, IReadOnlyList<string> args, string version, string command)
    {
        if (!_installation.CanUpdateInPlace)
        {
            prompter.Info($"anarchy-toolkit cannot replace itself while it is running. Update with: {command}");
            return null;
        }

        bool updated;
        try
        {
            updated = _installer.Update(_installation, version);
        }
        catch (Exception exception)
        {
            prompter.Info($"Could not update anarchy-toolkit ({ShortReason(exception)}). Update with: {command}");
            return null;
        }

        if (!updated)
        {
            prompter.Info($"Could not update anarchy-toolkit. Update with: {command}");
            return null;
        }

        int? exitCode = null;
        try
        {
            exitCode = _installer.Rerun(
                _installation, args, new Dictionary<string, string> { [NoUpdateCheckVariable] = "1" });
        }
        catch (Exception)
        {
            // The update succeeded; only the re-run failed, so the current command continues.
        }

        if (exitCode is null)
        {
            prompter.Info($"Updated to {version}; it is used from the next run.");
        }

        return exitCode;
    }

    private int? Ignore(IToolPrompter prompter, string version)
    {
        try
        {
            _settings.SaveIgnoredVersion(version);
            prompter.Info($"anarchy-toolkit {version} will not be offered again until a newer version is published.");
        }
        catch (Exception exception)
        {
            prompter.Info($"Could not save the anarchy-toolkit update settings: {ShortReason(exception)}");
        }

        return null;
    }

    private static string Label(ToolUpdateChoice choice) => choice switch
    {
        ToolUpdateChoice.Update => "Yes, update now",
        ToolUpdateChoice.NotNow => "Not now",
        _ => "Ignore this version"
    };

    private static string ShortReason(Exception exception)
    {
        var line = exception.Message.Split('\n', 2)[0].Trim();
        return line.Length == 0 ? exception.GetType().Name : line;
    }

    private static ToolInstallation DetectInstallation(
        Lazy<ISettings> settings, IReadOnlyDictionary<string, string?> environment)
    {
        try
        {
            string? globalPackages = environment.TryGetValue("NUGET_PACKAGES", out var packages)
                                     && !string.IsNullOrWhiteSpace(packages)
                ? packages
                : null;
            var baseDirectory = AppContext.BaseDirectory;
            var cliHome = ToolUpdateSettings.CliHome(environment);
            var installation = ToolInstallation.Detect(baseDirectory, globalPackages, cliHome, OperatingSystem.IsWindows());
            if (installation.Kind != ToolInstallationKind.Unknown || globalPackages is not null)
            {
                return installation;
            }

            return ToolInstallation.Detect(
                baseDirectory,
                SettingsUtility.GetGlobalPackagesFolder(settings.Value),
                cliHome,
                OperatingSystem.IsWindows());
        }
        catch (Exception)
        {
            return ToolInstallation.Unknown;
        }
    }

    private sealed class LazyVersionSource(Func<IToolVersionSource> create) : IToolVersionSource
    {
        public Task<NuGetVersion?> GetLatestVersionAsync(
            string packageId, bool includePrerelease, CancellationToken cancellationToken) =>
            create().GetLatestVersionAsync(packageId, includePrerelease, cancellationToken);
    }
}
