using Anarchy.Toolkit.Automation.Build.Component.Tasks;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Component;

public partial class BoilerplateTest
{
    [Fact]
    public void PackagedMakeTargets_DelegateConvertedCommandsAndKeepHookOptions()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "anarchy-make-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(root);
            BoilerplateTasks.Create(root, null, new BoilerplateOptions
            {
                Items = "Makefile,scripts"
            });

            var log = Path.Combine(root, "calls");
            var fakeBin = Path.Combine(root, "fake-bin");
            Directory.CreateDirectory(fakeBin);

            var environment = new Dictionary<string, string>
            {
                ["MAKE_TEST_LOG"] = log,
                ["MAKEFLAGS"] = string.Empty,
                ["ANARCHY_RELOAD_ENV"] = "false",
                ["PATH"] = fakeBin + Path.PathSeparator + (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            };

            WriteExecutable(Path.Combine(root, "scripts", "build.anarchy.sh"),
                "#!/usr/bin/env bash\n[[ -z ${ANARCHY_BUILD_TARGET+x} ]] || exit 1\nprintf '<%s>\\n' \"$@\" >> \"$MAKE_TEST_LOG\"\n");

            WriteExecutable(Path.Combine(root, "scripts", "bootstrap", "install-development-environment.sh"),
                "#!/usr/bin/env bash\nprintf '<bootstrap>\\n' >> \"$MAKE_TEST_LOG\"\n");

            WriteExecutable(Path.Combine(fakeBin, "dotnet"), """
                #!/usr/bin/env bash
                printf '<dotnet>\n' >> "$MAKE_TEST_LOG"
                for arg in "$@"; do
                    printf '<%s>\n' "$arg" >> "$MAKE_TEST_LOG"
                done

                """);

            File.Copy(Path.Combine(RepositoryRoot(), "scripts", "make", "targets", "monorepo.mk"),
                Path.Combine(root, "scripts", "make", "targets", "monorepo.mk"), overwrite: true);

            string RunMake(params string[] args)
            {
                File.WriteAllText(log, "");
                var result = LocalProcessTasks.Run(root, "make", args, environment);
                result.ExitCode.Should()
                    .Be(0, result.Output + result.Error);

                return File.ReadAllText(log);
            }

            string RunMonorepoMake(params string[] args)
            {
                File.WriteAllText(log, "");
                var result = LocalProcessTasks.Run(root, "make",
                    ["-f", "Makefile", "-f", "scripts/make/targets/monorepo.mk", .. args], environment);
                result.ExitCode.Should()
                    .Be(0, result.Output + result.Error);

                return File.ReadAllText(log);
            }

            RunMake("lint_fix", "AUTO_STAGE=true")
                .Should()
                .Contain("<LintFix>\n<--AutoStageLintFixes>\n<true>");

            RunMake("upgrade_dependencies", "LOCK=Minor", "UPGRADE=true")
                .Should()
                .Contain(
                    "<UpgradeDependencies>\n<--DependencyVersionLock>\n<Minor>\n<--DependencyUpgrade>\n<true>");

            // CI invokes the tests through recursive Make, which can export its TARGET in MAKEFLAGS.
            environment["MAKEFLAGS"] = " -- TARGET=PullRequest";
            RunMake("upgrade_dependencies", "LOCK=Minor", "UPGRADE=true")
                .Should().Be("<UpgradeDependencies>\n<--DependencyVersionLock>\n<Minor>\n<--DependencyUpgrade>\n<true>\n");
            environment["MAKEFLAGS"] = string.Empty;

            File.AppendAllText(Path.Combine(root, "Makefile"), """

                DOCKER_ROOT = fixture/docker
                DOCKER_COMPOSE_FILE_NAME = $(DOCKER_ROOT)/compose dev.yml
                FIXTURE_CONTAINERS := db broker
                WAIT_FOR = $(FIXTURE_CONTAINERS)
                FIXTURE_PROJECT := ./samples/Folder With Spaces/Demo.csproj
                PROJECT_PATH = $(FIXTURE_PROJECT)

                """);
            RunMake("start").Should()
                .Be("<DockerStart>\n<--DockerComposeFile>\n<fixture/docker/compose dev.yml>\n<--DockerWaitFor>\n<db>\n<broker>\n");
            RunMake("start", "DOCKER_COMPOSE_FILE_NAME=./$(literal)/compose.yml", "WAIT_FOR=").Should()
                .Be("<DockerStart>\n<--DockerComposeFile>\n<./$(literal)/compose.yml>\n<--DockerWaitFor>\n");
            const string composeOption = "<--DockerComposeFile>\n<fixture/docker/compose dev.yml>\n";
            RunMake("test").Should()
                .Be("<TestAll>\n" + composeOption);
            RunMake("flyway_migrate").Should()
                .Be("<FlywayMigrate>\n" + composeOption);
            RunMake("flyway_info").Should()
                .Be("<FlywayInfo>\n");
            RunMake("test_integration", "DOCKER_PROJECT_NAME=Team's $(literal)").Should()
                .Be("<TestIntegration>\n" + composeOption + "<--DockerProjectName>\n<Team's $(literal)>\n");
            RunMake("run_app").Should()
                .Be("<dotnet>\n<run>\n<--property:Configuration=Release>\n<--project>\n<./samples/Folder With Spaces/Demo.csproj>\n");

            const string literalAppName = "$(info FIXTURE_MAKE_VALUE_EXPANDED)Demo";
            var literalApp = LocalProcessTasks.Run(root, "make", ["anarchy_run_app", $"PROJECT_NAME={literalAppName}"], environment);
            literalApp.ExitCode.Should().Be(0, literalApp.Output + literalApp.Error);
            (literalApp.Output + literalApp.Error).Split('\n').Should().NotContain("FIXTURE_MAKE_VALUE_EXPANDED");
            File.ReadAllText(log).Should().EndWith($"<RunApp>\n<--AppName>\n<{literalAppName}>\n");

            var missingAppName = LocalProcessTasks.Run(root, "make", ["anarchy_run_app", "PROJECT_NAME="], environment);
            missingAppName.ExitCode.Should().NotBe(0);
            missingAppName.Output.Should().Contain("PROJECT_NAME is required");

            RunMake("git_hooks_enable",
                    "OPTIONS=--hook-type pre-push --skip-lint-fix --skip-test-static --skip-test-runtime --dry-run --force")
                .Should()
                .Contain(
                    "<EnableGitHook>\n<--HookType>\n<pre-push>\n<--HookSkipLintFix>\n<true>\n<--HookSkipTestStatic>\n<true>\n<--HookSkipTestRuntime>\n<true>\n<--HookDryRun>\n<true>\n<--HookForce>\n<true>");

            RunMake("git_hooks_show", "HOOK_TYPE=pre-push")
                .Should()
                .Contain("<ShowGitHooks>\n<--HookType>\n<pre-push>");

            RunMake("readme_map_sync", "DRY_RUN=true")
                .Should()
                .Contain("<SyncReadmeMap>\n<--BoilerplateDryRun>\n<true>");

            RunMake("git_hooks_disable")
                .Should()
                .Contain("<DisableGitHook>\n<--HookType>\n<pre-commit>");

            RunMake("git_hooks_enable", "OPTIONS=--help")
                .Should()
                .BeEmpty();

            RunMake("anarchy", "TARGET=Pack --Configuration Release")
                .Should()
                .Be("<Pack>\n<--Configuration>\n<Release>\n");

            RunMake("anarchy", "TARGET=Pack", "ENV=ci")
                .Should()
                .Be("<Pack>\n<--IsCiBuild>\n<true>\n");

            RunMake("anarchy", "TARGET=Pack --IsCiBuild false", "ENV=ci")
                .Should()
                .Be("<Pack>\n<--IsCiBuild>\n<false>\n");

            RunMake("anarchy", "TARGET=Pack --Configuration \"Release ; literal $(not-evaluated)\"")
                .Should()
                .Be("<Pack>\n<--Configuration>\n<Release ; literal $(not-evaluated)>\n");

            RunMake("anarchy_help")
                .Should()
                .Be("<--help>\n");

            RunMake("run_app", "PROJECT_PATH=./samples/Folder With Spaces/$(not-evaluated).csproj")
                .Should()
                .Be("<dotnet>\n<run>\n<--property:Configuration=Release>\n<--project>\n<./samples/Folder With Spaces/$(not-evaluated).csproj>\n");

            RunMonorepoMake("run_dotnet_tool",
                    "TOOL_ARGS=bootstrap Demo --output \"./tmp/with spaces\" \"literal;$(not-evaluated)\"")
                .Should()
                .Contain("<-->\n<bootstrap>\n<Demo>\n<--output>\n<./tmp/with spaces>\n<literal;$(not-evaluated)>\n");

            RunMonorepoMake("run_dotnet_tool")
                .Should()
                .EndWith("<-->\n");

            var sampleTargets = new Dictionary<string, string>
            {
                ["samples_run_api"] = "./samples/Samples.Api/Samples.Api.csproj",
                ["samples_run_job"] = "./samples/Samples.Job/Samples.Job.csproj",
                ["samples_run_mockserver"] = "./samples/Samples.MockServer/Samples.MockServer.csproj",
                ["samples_run_ui"] = "./samples/Samples.Ui/Samples.Ui.csproj",
                ["samples_run_worker"] = "./samples/Samples.Worker/Samples.Worker.csproj"
            };

            foreach (var (target, projectPath) in sampleTargets)
            {
                RunMonorepoMake(target)
                    .Should()
                    .Be($"<dotnet>\n<run>\n<--property:Configuration=Release>\n<--project>\n<{projectPath}>\n");
            }

            var help = LocalProcessTasks.Run(root, "make", ["help", "COMMAND=install"], environment);
            help.ExitCode.Should()
                .Be(0, help.Output + help.Error);

            help.Output.Should()
                .Contain("INSTALLATION")
                .And.Contain("Sets up the development environment");

            RunMake("install", "WITH_HOOKS=true")
                .Should()
                .Contain("<bootstrap>\n<Restore>\n<Compile>\n<EnableGitHook>\n<--HookSkipTestRuntime>\n<true>");

            RunMake("install", "ENV=ci")
                .Should()
                .Contain("<Restore>\n<--IsCiBuild>\n<true>\n<Compile>\n<--IsCiBuild>\n<true>")
                .And.NotContain("<bootstrap>");

            RunMake("validate_release", "RELEASE_BASE=main")
                .Should()
                .Contain("<ValidateLocalRelease>\n<--ReleaseBase>\n<main>");

            RunMake("container_publish_app_artifact", "APP_NAME=Api")
                .Should()
                .Contain("<ContainerPublishAppArtifact>\n<--AppName>\n<Api>");

            RunMake("container_image_build", "APP_NAME=Api")
                .Should()
                .Contain("<ContainerImageBuild>\n<--AppName>\n<Api>");

            RunMake("container_image_build", "APP_NAME=Team's Api & Tools")
                .Should()
                .Contain("<ContainerImageBuild>\n<--AppName>\n<Team's Api & Tools>");

            RunMake("container_image_push", "APP_NAME=Api")
                .Should()
                .Contain("<ContainerImagePush>\n<--AppName>\n<Api>");

            RunMake("boilerplate", "ITEMS=Makefile,scripts", "APPEND=true")
                .Should()
                .Contain("<SetupBoilerplate>\n<--BoilerplateItems>\n<Makefile,scripts>\n<--AppendExisting>\n<true>");

            RunMake("skills_sync", "PREFIX=shop")
                .Should()
                .Contain("<SyncAgentSkills>\n<--AgentSkillsPrefix>\n<shop>");

            RunMake("install_skills")
                .Should()
                .Contain("<SetupBoilerplate>\n<--BoilerplateItems>\n<skills>");

            RunMake("lint")
                .Should()
                .Be("<Lint>\n");

            RunMake("lint", "ENV=ci")
                .Should()
                .Be("<Lint>\n<--IsCiBuild>\n<true>\n");

            RunMake("compile", "ENV=ci")
                .Should()
                .Be("<Compile>\n<--IsCiBuild>\n<true>\n");

            RunMake("pull_request", "ENV=ci")
                .Should()
                .Be("<PullRequest>\n" + composeOption + "<--IsCiBuild>\n<true>\n");

            RunMake("test_unit", "COMPILE=true")
                .Should()
                .Be("<Compile>\n<TestUnit>\n");

            RunMake("test_integration", "COMPILE=true")
                .Should()
                .Be("<Compile>\n<TestIntegration>\n" + composeOption);

            RunMake("test_end_to_end", "COMPILE=true")
                .Should()
                .Be("<Compile>\n<TestEndToEnd>\n" + composeOption);

            var unknownTarget = LocalProcessTasks.Run(root, "make", ["compiel"], environment);
            unknownTarget.ExitCode.Should()
                .Be(0, unknownTarget.Output + unknownTarget.Error);

            (unknownTarget.Output + unknownTarget.Error).Should()
                .Contain("UNKNOWN TARGET 'compiel'")
                .And.Contain("make")
                .And.Contain("help");

            var invalid = LocalProcessTasks.Run(root, "make", ["git_hooks_enable", "OPTIONS=--unknown"], environment);
            invalid.ExitCode.Should()
                .NotBe(0);

            invalid.Error.Should()
                .Contain("Unknown option: --unknown");

            var missingType =
                LocalProcessTasks.Run(root, "make", ["git_hooks_enable", "OPTIONS=--hook-type"], environment);

            missingType.ExitCode.Should()
                .NotBe(0);

            missingType.Error.Should()
                .Contain("Missing hook type");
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
    public void PackagedMakeHelp_ListsAndFiltersEveryGroupedTargetWithItsOptions()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "anarchy-make-help-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(root);
            BoilerplateTasks.Create(root, null, new BoilerplateOptions
            {
                Items = "Makefile,scripts"
            });

            File.WriteAllText(Path.Combine(root, "scripts", "make", "targets", "aliases.mk"), """
                alpha_beta gamma_delta omega_zeta: #? A grouped target
                #! A shared warning
                #+ SHARED|str|A shared option

                """);

            (string Output, string[] Targets) RunHelp(params string[] args)
            {
                var result = LocalProcessTasks.Run(root, "make", ["help_dynamic", .. args]);
                result.ExitCode.Should()
                    .Be(0, result.Output + result.Error);

                var output = AnsiEscapeRegex().Replace(result.Output, "");
                var targets = TargetRegex().Matches(output)
                    .Select(match => match.Groups[1].Value)
                    .ToArray();

                return (output, targets);
            }

            var all = RunHelp();
            all.Targets.Should()
                .Contain([
                    "anarchy", "anarchy_help", "alpha_beta",
                    "gamma_delta", "omega_zeta"
                ]);

            all.Output.Split("A shared warning")
                .Length.Should()
                .Be(4);

            all.Output.Split("A shared option")
                .Length.Should()
                .Be(4);

            foreach (var name in new[] { "alpha_beta", "gamma_delta", "omega_zeta" })
            {
                var help = RunHelp("COMMAND=" + name);
                help.Targets.Should()
                    .Equal(name);

                help.Output.Should()
                    .Contain("A grouped target")
                    .And.Contain("A shared warning")
                    .And.Contain("A shared option");
            }

            foreach (var name in new[] { "anarchy", "anarchy_help" })
            {
                var help = RunHelp("COMMAND=" + name);
                help.Targets.Should()
                    .Equal(name);

                if (name is "anarchy")
                {
                    help.Output.Should().Contain("TARGET");
                }
            }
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
    public void PackagedInstall_BootstrapsSdkBeforeInvokingFallout()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "anarchy-install-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(root);
            BoilerplateTasks.Create(root, null, new BoilerplateOptions
            {
                Items = "Makefile,scripts,global.json"
            });

            var home = Path.Combine(root, "home");
            var bin = Path.Combine(root, "fake-bin");
            var log = Path.Combine(root, "dotnet.log");
            Directory.CreateDirectory(home);
            Directory.CreateDirectory(bin);

            WriteExecutable(Path.Combine(bin, "dotnet"), "#!/bin/bash\nexit 1\n");
            WriteExecutable(Path.Combine(bin, "curl"), """
                                                  #!/bin/bash
                                                  set -eu
                                                  while [ "$1" != "-Lsfo" ]; do shift; done
                                                  cat > "$2" <<'INSTALLER'
                                                  #!/bin/bash
                                                  set -eu
                                                  while [ "$1" != "--install-dir" ]; do shift; done
                                                  mkdir -p "$2"
                                                  cat > "$2/dotnet" <<'DOTNET'
                                                  #!/bin/bash
                                                  if [ "${1:-}" = --version ]; then echo 10.0.302; else printf '%s\n' "$*" >> "$FAKE_DOTNET_LOG"; fi
                                                  DOTNET
                                                  chmod +x "$2/dotnet"
                                                  INSTALLER

                                                  """);

            var environment = new Dictionary<string, string>
            {
                ["HOME"] = home,
                ["SHELL"] = "/bin/bash",
                ["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                ["DOTNET_INSTALL_DIR"] = Path.Combine(home, ".dotnet"),
                ["DOTNET_ROOT"] = "",
                ["ANARCHY_RELOAD_ENV"] = "true",
                ["FAKE_DOTNET_LOG"] = log
            };

            var result = LocalProcessTasks.Run(root, "make", ["install", "WITH_HOOKS=true"], environment);
            result.ExitCode.Should()
                .Be(0, result.Output + result.Error);

            var calls = File.ReadAllText(log);
            calls.Should()
                .Contain("dev-certs https --trust")
                .And.Contain("-- Restore")
                .And.Contain("-- Compile")
                .And.Contain("-- EnableGitHook --HookSkipTestRuntime true");

            File.ReadAllText(Path.Combine(home, ".bash_profile"))
                .Should()
                .Contain("DOTNET_ROOT")
                .And.Contain("ASPNETCORE_ENVIRONMENT");

            var profile = Path.Combine(home, ".bash_profile");
            var helper = Path.Combine(root, "scripts", "bootstrap", "shell-profile-path.sh");
            File.Delete(profile);
            LocalProcessTasks.Run(root, "bash", [helper, "--read-only"], environment).ExitCode.Should().Be(0);
            File.Exists(profile).Should().BeFalse();
            LocalProcessTasks.Run(root, "bash", [helper], environment).ExitCode.Should().Be(0);
            File.Exists(profile).Should().BeTrue();
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [GeneratedRegex("\\x1b\\[[0-9;]*m", RegexOptions.None, 1000)]
    private static partial Regex AnsiEscapeRegex();

    [GeneratedRegex(@"(?m)^  (\S+)\s+", RegexOptions.None, 1000)]
    private static partial Regex TargetRegex();

    [UnsupportedOSPlatform("windows")]
    private static void WriteExecutable(string path, string content)
    {
        File.WriteAllText(path, content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static string RepositoryRoot([CallerFilePath] string path = "")
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(path)!);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Anarchy.Toolkit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Could not find Anarchy.Toolkit.sln.");
    }
}
