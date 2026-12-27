using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using AwesomeAssertions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Component;

public class PackagingMakeTest
{
    [Fact]
    public void ReleaseBump_PassesPlanAndOptionalValuesAsSingleArguments()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();
        const string plan = "Automation=major, Testing.Runtime.Web=minor";
        const string baseline = "refs/heads/release 'candidate' \"quoted\"";
        const string exempt = "New Package,Other'Package;not-a-command";

        var result = fixture.Run($"RELEASE_PLAN={plan}", $"RELEASE_BASE={baseline}", $"RELEASE_EXEMPT={exempt}");

        result.ExitCode.Should().Be(0, result.Output + result.Error);
        result.Arguments.Should().Equal("GeneratePlannedRelease", "--ReleasePlan", plan, "--ReleaseBase", baseline,
            "--ReleaseExempt", exempt);
        AssertNoUnknownTarget(result);

        var validation = fixture.RunTarget("validate_release", "RELEASE_BASE=v1", $"RELEASE_EXEMPT={exempt}");

        validation.ExitCode.Should().Be(0, validation.Output + validation.Error);
        validation.Arguments.Should().Equal("ValidateLocalRelease", "--ReleaseBase", "v1", "--ReleaseExempt", exempt);
        AssertNoUnknownTarget(validation);
    }

    [Fact]
    public void ReleaseBump_ExportsValuesDefinedInIncludingMakefileToRecursiveMake()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();

        var result = fixture.RunWithMakefileVariables("""
            RELEASE_PLAN := Automation=major, Testing.Runtime.Web=minor
            RELEASE_BASE := release candidate
            RELEASE_EXEMPT := New Package
            """);

        result.ExitCode.Should().Be(0, result.Output + result.Error);
        result.Arguments.Should().Equal("GeneratePlannedRelease", "--ReleasePlan", "Automation=major, Testing.Runtime.Web=minor",
            "--ReleaseBase", "release candidate", "--ReleaseExempt", "New Package");
        AssertNoUnknownTarget(result);
    }

    [Fact]
    public void ReleaseBump_OmitsUndefinedOptionalVariables()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();

        var result = fixture.Run("RELEASE_PLAN=Automation=major,Testing.Runtime.Web=minor");

        result.ExitCode.Should().Be(0, result.Output + result.Error);
        result.Arguments.Should().Equal("GeneratePlannedRelease", "--ReleasePlan", "Automation=major,Testing.Runtime.Web=minor");
        AssertNoUnknownTarget(result);
    }

    [Theory]
    [InlineData("RELEASE_EXEMPT=")]
    [InlineData("RELEASE_EXEMPT=  ")]
    public void ReleaseBump_TreatsBlankExemptionAsNone(string exemption)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();

        var planned = fixture.Run("RELEASE_PLAN=Automation=major", exemption);

        planned.ExitCode.Should().Be(0, planned.Output + planned.Error);
        planned.Arguments.Should().Equal("GeneratePlannedRelease", "--ReleasePlan", "Automation=major");

        var single = fixture.Run("RELEASE_PROJECT=Automation", "RELEASE_BUMP=patch", exemption);

        single.ExitCode.Should().Be(0, single.Output + single.Error);
        single.Arguments.Should().Equal("GenerateLocalRelease", "--ReleaseProject", "Automation", "--ReleaseBump", "patch");

        var validation = fixture.RunTarget("validate_release", "RELEASE_BASE=v1", exemption);

        validation.ExitCode.Should().Be(0, validation.Output + validation.Error);
        validation.Arguments.Should().Equal("ValidateLocalRelease", "--ReleaseBase", "v1");
    }

    [Theory]
    [InlineData("RELEASE_PROJECT=Automation Tool", "--ReleaseProject", "Automation Tool")]
    [InlineData("RELEASE_BUMP=major invalid", "--ReleaseBump", "major invalid")]
    public void ReleaseBump_ForwardsConflictingOptionsAndFailsWithoutExecutingRelease(string assignment, string option, string value)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();

        var result = fixture.Run("RELEASE_PLAN=Automation=major", assignment);

        result.ExitCode.Should().NotBe(0);
        result.Arguments.Should().Equal("GeneratePlannedRelease", "--ReleasePlan", "Automation=major", option, value);
        result.Error.Should().Contain("conflicting release options");
        AssertNoUnknownTarget(result);
    }

    [Fact]
    public void ReleaseBump_RejectsExemptionWithoutPlanBeforeCallingBuild()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();

        var result = fixture.Run("RELEASE_PROJECT=Automation", "RELEASE_BUMP=major", "RELEASE_EXEMPT=NewPackage");

        result.ExitCode.Should().NotBe(0);
        result.Output.Should().Contain("RELEASE_EXEMPT requires RELEASE_PLAN");
        result.Arguments.Should().BeEmpty();
        AssertNoUnknownTarget(result);
    }

    [Theory]
    [InlineData("RELEASE_PROJECT=Automation")]
    [InlineData("RELEASE_BUMP=major")]
    public void ReleaseBump_RejectsIncompleteLegacyOptionsBeforeCallingBuild(string assignment)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();

        var result = fixture.Run(assignment);

        result.ExitCode.Should().NotBe(0);
        result.Arguments.Should().BeEmpty();
        AssertNoUnknownTarget(result);
    }

    [Fact]
    public void ReleaseBump_StillDelegatesLegacyProjectAndBump()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new MakeFixture();

        var result = fixture.Run("RELEASE_PROJECT=Automation", "RELEASE_BUMP=major");

        result.ExitCode.Should().Be(0, result.Output + result.Error);
        result.Arguments.Should().Equal("GenerateLocalRelease", "--ReleaseProject", "Automation", "--ReleaseBump", "major");
        AssertNoUnknownTarget(result);
    }

    private static void AssertNoUnknownTarget(MakeResult result) =>
        (result.Output + result.Error).Should().NotContain("UNKNOWN TARGET");

    private sealed record MakeResult(int ExitCode, string Output, string Error, string[] Arguments);

    private sealed class MakeFixture : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "anarchy-packaging-make-" + Guid.NewGuid().ToString("N"));
        private readonly string _log;

        public MakeFixture()
        {
            Directory.CreateDirectory(_root);
            BoilerplateTasks.Create(_root, null, new BoilerplateOptions { Items = "Makefile,scripts" });
            _log = Path.Combine(_root, "arguments");
            // The fake records exact argument boundaries and simulates rejection of conflicting options.
            // It never invokes the build or edits a project. The real target's validation is covered separately.
            File.WriteAllText(Path.Combine(_root, "scripts", "build.anarchy.sh"), """
                #!/usr/bin/env bash
                printf '%s\0' "$@" > "$MAKE_TEST_LOG"
                if [[ "${1:-}" == GeneratePlannedRelease ]]; then
                    for arg in "$@"; do
                        case "$arg" in
                            --ReleaseProject|--ReleaseBump)
                                printf '%s\n' 'conflicting release options' >&2
                                exit 64
                                ;;
                        esac
                    done
                fi
                """);
        }

        public MakeResult Run(params string[] assignments) => RunMake(null, "release_bump", assignments);

        public MakeResult RunTarget(string target, params string[] assignments) => RunMake(null, target, assignments);

        public MakeResult RunWithMakefileVariables(string variables)
        {
            const string wrapper = "Wrapper.mk";
            File.WriteAllText(Path.Combine(_root, wrapper), variables + "\ninclude Makefile\n");
            return RunMake(wrapper, "release_bump", []);
        }

        private MakeResult RunMake(string? makefile, string target, string[] assignments)
        {
            var start = new ProcessStartInfo("make")
            {
                WorkingDirectory = _root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            // Ignore caller and parent-make settings so an omitted optional variable really is undefined.
            foreach (var name in new[] { "RELEASE_PLAN", "RELEASE_BASE", "RELEASE_EXEMPT", "RELEASE_PROJECT", "RELEASE_BUMP",
                         "MAKEFLAGS", "GNUMAKEFLAGS", "MAKEFILES", "MFLAGS", "MAKEOVERRIDES", "MAKELEVEL", "MAKE", "TARGET",
                         "SCRIPTS_DIR", "PROJECT_ROOT", "ENV" })
            {
                start.Environment.Remove(name);
            }

            start.Environment["MAKE_TEST_LOG"] = _log;
            start.Environment["ANARCHY_RELOAD_ENV"] = "false";
            if (makefile != null)
            {
                start.ArgumentList.Add("-f");
                start.ArgumentList.Add(makefile);
            }
            start.ArgumentList.Add(target);
            foreach (var assignment in assignments)
            {
                start.ArgumentList.Add(assignment);
            }

            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            var arguments = File.Exists(_log) ? File.ReadAllText(_log).Split('\0')[..^1] : [];
            return new MakeResult(process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult(), arguments);
        }

        public void Dispose() => TestDirectory.Delete(_root);
    }
}
