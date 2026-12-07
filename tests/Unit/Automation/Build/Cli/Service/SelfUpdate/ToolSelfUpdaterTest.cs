using Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;
using AwesomeAssertions;
using NuGet.Versioning;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Service.SelfUpdate;

public sealed class ToolSelfUpdaterTest : IDisposable
{
    private static readonly ToolInstallation Global =
        new(ToolInstallationKind.Global, "/home/me/.dotnet/tools", IsWindows: false);

    private readonly string _directory = Directory.CreateTempSubdirectory("anarchy-self-update-").FullName;
    private readonly FakeInstaller _installer = new();

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData("ANARCHY_TOOLKIT_NO_UPDATE_CHECK", "TRUE")]
    [InlineData("ANARCHY_TOOLKIT_NO_UPDATE_CHECK", "1")]
    [InlineData("CI", "true")]
    [InlineData("TF_BUILD", "True")]
    [InlineData("GITHUB_ACTIONS", "true")]
    public void Run_SkipsWithoutLookingUpWhenDisabledOrInCi(string variable, string value)
    {
        var source = new FakeSource("2.0.0");
        var prompter = new ScriptedPrompter();

        Updater(source, environment: new Dictionary<string, string?> { [variable] = value })
            .Run(prompter, [], interactive: true).Should().BeNull();

        source.Calls.Should().Be(0);
        prompter.Messages.Should().BeEmpty();
    }

    [Fact]
    public void Run_SkipsUnknownInstallations()
    {
        var source = new FakeSource("2.0.0");

        Updater(source, installation: ToolInstallation.Unknown).Run(new ScriptedPrompter(), [], interactive: true)
            .Should().BeNull();

        source.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData("1.0.0")]
    [InlineData("0.9.0")]
    [InlineData(null)]
    public void Run_IsSilentWhenNoNewerVersion(string? latest)
    {
        var prompter = new ScriptedPrompter();

        Updater(new FakeSource(latest)).Run(prompter, [], interactive: true).Should().BeNull();

        prompter.Messages.Should().BeEmpty();
    }

    [Fact]
    public void Run_ExcludesPrereleasesUnlessCurrentIsPrerelease()
    {
        var source = new FakeSource((string?)null);

        Updater(source).Run(new ScriptedPrompter(), [], interactive: false);
        Updater(source, current: "1.0.0-beta.1").Run(new ScriptedPrompter(), [], interactive: false);

        source.IncludePrerelease.Should().Equal(false, true);
    }

    [Fact]
    public void Run_ReportsLookupFailuresDiscreetly()
    {
        var prompter = new ScriptedPrompter();

        Updater(new FakeSource(new HttpRequestException("Connection refused")))
            .Run(prompter, [], interactive: true).Should().BeNull();

        prompter.Messages.Should().ContainSingle().Which.Should()
            .Be("Could not check for anarchy-toolkit updates: Connection refused");
        prompter.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Run_ReportsTimeoutsDiscreetly()
    {
        var prompter = new ScriptedPrompter();

        Updater(new FakeSource(new OperationCanceledException())).Run(prompter, [], interactive: true).Should().BeNull();

        prompter.Messages.Should().ContainSingle().Which.Should().Contain("timed out");
    }

    [Fact]
    public void Run_NonInteractive_PrintsTheUpdateCommand()
    {
        var prompter = new ScriptedPrompter();

        Updater(new FakeSource("2.0.0")).Run(prompter, [], interactive: false).Should().BeNull();

        prompter.Messages.Should().ContainSingle().Which.Should().Be(
            "anarchy-toolkit 2.0.0 is available (current 1.0.0). Update with: " +
            "dotnet tool update --global Anarchy.Toolkit.Automation.Build.Cli --version 2.0.0");
        _installer.Updates.Should().BeEmpty();
    }

    [Fact]
    public void Run_NotNow_ContinuesWithoutUpdating()
    {
        Updater(new FakeSource("2.0.0")).Run(new ScriptedPrompter(ToolUpdateChoice.NotNow), [], interactive: true)
            .Should().BeNull();

        _installer.Updates.Should().BeEmpty();
    }

    [Fact]
    public void Run_Ignore_RemembersTheVersionUntilANewerOne()
    {
        Updater(new FakeSource("2.0.0")).Run(new ScriptedPrompter(ToolUpdateChoice.Ignore), [], interactive: true)
            .Should().BeNull();

        var again = new ScriptedPrompter();
        Updater(new FakeSource("2.0.0")).Run(again, [], interactive: true).Should().BeNull();
        again.Messages.Should().BeEmpty();

        var newer = new ScriptedPrompter(ToolUpdateChoice.NotNow);
        Updater(new FakeSource("2.1.0")).Run(newer, [], interactive: true);
        newer.Messages.Should().ContainSingle().Which.Should().Contain("2.1.0 is available");
    }

    [Fact]
    public void Run_Ignore_ReportsSaveFailuresDiscreetly()
    {
        File.WriteAllText(Path.Combine(_directory, "blocker"), "");
        var settings = new ToolUpdateSettings(Path.Combine(_directory, "blocker", "settings.json"));
        var prompter = new ScriptedPrompter(ToolUpdateChoice.Ignore);

        Updater(new FakeSource("2.0.0"), settings: settings).Run(prompter, [], interactive: true).Should().BeNull();

        prompter.Messages.Should().Contain(m => m.StartsWith("Could not save the anarchy-toolkit update settings"));
    }

    [Fact]
    public void Run_Update_ReRunsTheCommandWithoutTheCheck()
    {
        _installer.RerunExitCode = 7;

        Updater(new FakeSource("2.0.0"))
            .Run(new ScriptedPrompter(ToolUpdateChoice.Update), ["new", "api"], interactive: true).Should().Be(7);

        _installer.Updates.Should().Equal("2.0.0");
        _installer.Reruns.Should().ContainSingle().Which.Should().Equal("new", "api");
        _installer.RerunEnvironment.Should().Contain("ANARCHY_TOOLKIT_NO_UPDATE_CHECK", "1");
    }

    [Fact]
    public void Run_Update_FailureShowsTheManualCommandAndContinues()
    {
        _installer.UpdateSucceeds = false;
        var prompter = new ScriptedPrompter(ToolUpdateChoice.Update);

        Updater(new FakeSource("2.0.0")).Run(prompter, [], interactive: true).Should().BeNull();

        prompter.Messages.Should().Contain(m => m.Contains("Update with: dotnet tool update --global"));
        prompter.Errors.Should().BeEmpty();
        _installer.Reruns.Should().BeEmpty();
    }

    [Fact]
    public void Run_Update_OnWindowsGlobalOnlyShowsTheCommand()
    {
        var installation = Global with { IsWindows = true };
        var prompter = new ScriptedPrompter(ToolUpdateChoice.Update);

        Updater(new FakeSource("2.0.0"), installation: installation).Run(prompter, [], interactive: true)
            .Should().BeNull();

        _installer.Updates.Should().BeEmpty();
        prompter.Messages.Should().Contain(m => m.Contains("Update with: dotnet tool update --global"));
    }

    [Fact]
    public void Run_Update_WhenReRunCannotStart_UsesTheNewVersionNextTime()
    {
        _installer.RerunExitCode = null;
        var prompter = new ScriptedPrompter(ToolUpdateChoice.Update);

        Updater(new FakeSource("2.0.0")).Run(prompter, [], interactive: true).Should().BeNull();

        prompter.Messages.Should().Contain("Updated to 2.0.0; it is used from the next run.");
    }

    private ToolSelfUpdater Updater(
        FakeSource source,
        ToolInstallation? installation = null,
        string current = "1.0.0",
        ToolUpdateSettings? settings = null,
        Dictionary<string, string?>? environment = null) =>
        new(
            source,
            _installer,
            settings ?? new ToolUpdateSettings(Path.Combine(_directory, "settings.json")),
            NuGetVersion.Parse(current),
            installation ?? Global,
            environment ?? []);

    private sealed class FakeSource : IToolVersionSource
    {
        private readonly NuGetVersion? _latest;
        private readonly Exception? _failure;

        public FakeSource(string? latest) => _latest = latest is null ? null : NuGetVersion.Parse(latest);

        public FakeSource(Exception failure) => _failure = failure;

        public int Calls { get; private set; }

        public List<bool> IncludePrerelease { get; } = [];

        public Task<NuGetVersion?> GetLatestVersionAsync(
            string packageId, bool includePrerelease, CancellationToken cancellationToken)
        {
            Calls++;
            IncludePrerelease.Add(includePrerelease);
            return _failure is null ? Task.FromResult(_latest) : Task.FromException<NuGetVersion?>(_failure);
        }
    }

    private sealed class FakeInstaller : IToolInstaller
    {
        public bool UpdateSucceeds { get; set; } = true;

        public int? RerunExitCode { get; set; }

        public List<string> Updates { get; } = [];

        public List<IReadOnlyList<string>> Reruns { get; } = [];

        public IReadOnlyDictionary<string, string>? RerunEnvironment { get; private set; }

        public bool Update(ToolInstallation installation, string version)
        {
            Updates.Add(version);
            return UpdateSucceeds;
        }

        public int? Rerun(
            ToolInstallation installation, IReadOnlyList<string> args, IReadOnlyDictionary<string, string> environment)
        {
            Reruns.Add(args);
            RerunEnvironment = environment;
            return RerunExitCode;
        }
    }
}
