using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Testing.Automation;
using Anarchy.Toolkit.Testing.Automation.Helpers;
using AwesomeAssertions;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

/// <summary>
/// The plug-and-play preset verification (G8): a bootstrapped and scaffolded solution builds, passes the layering check and
/// answers its health endpoint with no edits. Toolkit packages are compiled from the checked-out sources. The generated
/// files themselves are covered by the unit <c>PresetScaffoldTest</c>.
/// </summary>
public sealed partial class PresetVerificationTest
{
    private const string Stage = "acceptance";
    private static readonly string[] ParameterStorePaths = [$"/sample/{Stage}/orders", "/sample/shared"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PresetSolution_BuildsChecksLayeringAndEveryHostAnswersHealthWithItsParameterStore()
    {
        var repository = FindRepository();
        var root = PresetVerificationRun.TemporaryRoot("anarchy-acceptance-");
        try
        {
            await PresetVerificationRun.RunAsync(new PresetVerificationOptions
            {
                Preset = Path.Combine(repository, "tests", "EndToEnd", "Automation", "Build", "Cli", "Presets", "Sample"),
                SolutionName = "Shop",
                Root = root,
                Cli = SourceCli,
                Environment = new Dictionary<string, string>
                {
                    ["DOTNET_ENVIRONMENT"] = "Testing",
                    ["ASPNETCORE_ENVIRONMENT"] = "Testing",
                    ["SAMPLE_STAGE"] = Stage
                },
                ExpectedParameterStorePaths = ParameterStorePaths,
                // The layering check runs on the generated projects, before their toolkit packages become project references.
                AfterScaffold = (context, _) => UseCheckedOutToolkitAsync(repository, context.BuildProject),
                BeforeBuild = (context, _) => UseCheckedOutToolkitAsync(repository,
                    Directory.EnumerateFiles(Path.Combine(context.Root, "src"), "*.csproj", SearchOption.AllDirectories).ToArray()),
                LambdaRunnerTestKitReference =
                    $"<ProjectReference Include=\"{Path.Combine(repository, "src", "Testing.Runtime.Web.Aws", "Testing.Runtime.Web.Aws.csproj")}\" />",
                BuildLock = RepositoryBuildLock.AcquireAsync,
                VerifyHost = (kind, health) => {
                    var host = kind.ToString();
                    health.GetProperty("recorder").GetString().Should().Be("SampleMetricRecorder", host);
                    health.GetProperty("statsDClients").GetInt32().Should().Be(1, host);
                    health.GetProperty("correlationHeader").GetString().Should().Be("X-Sample-Correlation-Id", host);
                    health.GetProperty("writer").GetString().Should().Be("SampleHealthResponseWriter", host);
                    health.GetProperty("heartbeat").GetBoolean().Should().Be(kind == PresetHostKind.ContainerJob, host);
                    health.GetProperty("hook").GetString().Should().Be("ran", host);
                    health.GetProperty("parameterStoreSources").GetInt32().Should().Be(ParameterStorePaths.Length, host);
                }
            }, Ct);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task SolutionWithoutPreset_ApiAndJobAnswerHealth()
    {
        var root = PresetVerificationRun.TemporaryRoot("anarchy-acceptance-default-");
        try
        {
            var repository = FindRepository();
            await SourceCli(root, ["bootstrap", "Shop", "--output", root, "--no-tests"], Ct);
            await SourceCli(root, ["scaffold", "api", "Orders", "--container"], Ct);
            await SourceCli(root, ["scaffold", "job", "Reports", "--container"], Ct);
            await UseCheckedOutToolkitAsync(repository, Path.Combine(root, "build", "_build.csproj"));
            await UseCheckedOutToolkitAsync(repository, Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories).ToArray());

            var api = Directory.EnumerateFiles(Path.Combine(root, "src"), "Orders.csproj", SearchOption.AllDirectories).Single();
            var job = Directory.EnumerateFiles(Path.Combine(root, "src"), "Reports.csproj", SearchOption.AllDirectories).Single();
            var apiPort = await FreePorts.UseInEntryPointAsync(Path.Combine(Path.GetDirectoryName(api)!, "EntryPoint.cs"), Ct);
            foreach (var project in new[] { api, job })
            {
                await BuildAsync(root, "build", project, "-c", "Release", "-p:TreatWarningsAsErrors=true");
            }

            // The generated sources already follow the solution's formatting and code-style rules.
            var solution = Directory.EnumerateFiles(root, "*.sln*").Single();
            await BuildAsync(root, "format", solution, "--verify-no-changes", "--include", "src/", "build/");

            var local = new Dictionary<string, string> { ["DOTNET_ENVIRONMENT"] = "Development", ["ASPNETCORE_ENVIRONMENT"] = "Development" };
            (await HealthProbe.ProbeAsync(api, apiPort, local, cancellationToken: Ct)).GetProperty("status").GetString().Should().Be("healthy");
            var jobPort = FreePorts.Next();
            (await HealthProbe.ProbeAsync(job, jobPort, new Dictionary<string, string>(local) { ["PORT"] = jobPort.ToString() }, cancellationToken: Ct))
                .GetProperty("status").GetString().Should().Be("healthy");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    // The CLI runs in process from the checked-out sources.
    private static Task SourceCli(string workingDirectory, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var prompter = new ScriptedPrompter();
        var application = new ToolApplication(prompter, Fixture.ToolkitSolutionFixture.Versions, workingDirectory);
        application.Run([.. arguments], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
        return Task.CompletedTask;
    }

    // Toolkit package references become project references to the checked-out sources.
    private static async Task UseCheckedOutToolkitAsync(string repository, params string[] projects)
    {
        foreach (var project in projects)
        {
            var content = PackageReferenceRegex().Replace(await File.ReadAllTextAsync(project, Ct),
                match => $"<ProjectReference Include=\"{Path.Combine(repository, "src", match.Groups[1].Value, match.Groups[1].Value + ".csproj")}\" />");
            await File.WriteAllTextAsync(project, content, Ct);
        }
    }

    private static async Task BuildAsync(string directory, params string[] arguments)
    {
        using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(Ct);
        await ProcessRunner.RunAsync(directory, "dotnet", arguments, cancellationToken: Ct);
    }

    private static string FindRepository()
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Anarchy.Toolkit.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("The toolkit solution was not found.");
    }

    [GeneratedRegex("<PackageReference Include=\"Anarchy\\.Toolkit\\.([^\"]+)\" />", RegexOptions.None, 1000)]
    private static partial Regex PackageReferenceRegex();
}
