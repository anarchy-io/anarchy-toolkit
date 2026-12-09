using Anarchy.Toolkit.Testing.Automation.Helpers;
using System.Text.Json;

namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>The health body of each host and the Parameter Store paths they requested.</summary>
public sealed record PresetAcceptanceResult(IReadOnlyDictionary<AcceptanceHostKind, JsonElement> Health, IReadOnlyCollection<string> ParameterStorePaths);

/// <summary>
/// The preset acceptance run: bootstraps a solution with the preset into a folder, scaffolds a container API, a Lambda
/// API and a container job, runs <c>CheckLayering</c>, builds every host in Release with warnings as errors, then
/// probes each host's health against a fake Systems Manager endpoint. Every host must answer <c>healthy</c> and the
/// requested Parameter Store paths must equal the expected ones; preset-specific checks go in
/// <see cref="PresetAcceptanceOptions.VerifyHost"/>.
/// </summary>
public static class PresetAcceptanceRun
{
    /// <summary>Runs the acceptance with <paramref name="options"/>.</summary>
    /// <exception cref="PresetAcceptanceException">A step or base assertion failed.</exception>
    public static async Task<PresetAcceptanceResult> RunAsync(PresetAcceptanceOptions options, CancellationToken cancellationToken = default)
    {
        var root = options.Root ?? TemporaryRoot("anarchy-preset-acceptance-");
        try
        {
            return await RunInAsync(root, options, cancellationToken);
        }
        finally
        {
            if (options.Root is null)
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>Creates a temporary folder whose path has one spelling (macOS links <c>/var</c> to <c>/private/var</c>).</summary>
    public static string TemporaryRoot(string prefix)
    {
        var root = Directory.CreateTempSubdirectory(prefix).FullName;
        return root.StartsWith("/var/", StringComparison.Ordinal) ? "/private" + root : root;
    }

    internal static IReadOnlyList<string> BootstrapArguments(PresetAcceptanceOptions options, string root) =>
        ["bootstrap", options.SolutionName, "--output", root, "--no-tests", "--preset", options.Preset, .. options.BootstrapArguments];

    internal static IReadOnlyList<IReadOnlyList<string>> ScaffoldArguments(PresetAcceptanceOptions options) =>
    [
        ["scaffold", "api", options.ContainerApiName, "--container", .. options.ScaffoldArguments],
        ["scaffold", "api", options.LambdaApiName, "--lambda-api", .. options.ScaffoldArguments],
        ["scaffold", "job", options.ContainerJobName, "--container", .. options.ScaffoldArguments]
    ];

    internal static Dictionary<string, string> HostEnvironment(PresetAcceptanceOptions options, string parameterStoreUrl)
    {
        var environment = new Dictionary<string, string>(options.Environment) { ["AWS_ENDPOINT_URL_SSM"] = parameterStoreUrl };
        environment.TryAdd("AWS_REGION", "eu-west-1");
        environment.TryAdd("AWS_ACCESS_KEY_ID", "test");
        environment.TryAdd("AWS_SECRET_ACCESS_KEY", "test");
        return environment;
    }

    internal static void Verify(PresetAcceptanceOptions options, IReadOnlyDictionary<AcceptanceHostKind, JsonElement> health,
        IReadOnlyCollection<string> recordedPaths)
    {
        foreach (var (kind, body) in health)
        {
            var status = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("status", out var value) ? value.ToString() : null;
            if (status != "healthy")
            {
                throw new PresetAcceptanceException($"{kind} is not healthy: {body}");
            }

            options.VerifyHost?.Invoke(kind, body);
        }

        if (!PathsMatch(options.ExpectedParameterStorePaths, recordedPaths))
        {
            throw new PresetAcceptanceException(
                $"Expected Parameter Store paths [{string.Join(", ", options.ExpectedParameterStorePaths)}] but the hosts requested [{string.Join(", ", recordedPaths)}].");
        }
    }

    internal static bool PathsMatch(IEnumerable<string> expected, IEnumerable<string> recorded) =>
        new HashSet<string>(expected, StringComparer.Ordinal).SetEquals(recorded);

    private static async Task<PresetAcceptanceResult> RunInAsync(string root, PresetAcceptanceOptions options, CancellationToken cancellationToken)
    {
        await options.Cli(root, BootstrapArguments(options, root), cancellationToken);
        foreach (var arguments in ScaffoldArguments(options))
        {
            await options.Cli(root, arguments, cancellationToken);
        }

        var hosts = new Dictionary<AcceptanceHostKind, string>
        {
            [AcceptanceHostKind.ContainerApi] = FindProject(root, options.ContainerApiName),
            [AcceptanceHostKind.LambdaApi] = FindProject(root, options.LambdaApiName),
            [AcceptanceHostKind.ContainerJob] = FindProject(root, options.ContainerJobName)
        };
        var runner = await LambdaRunner.WriteAsync(Path.Combine(root, "runner"), hosts[AcceptanceHostKind.LambdaApi],
            options.LambdaRunnerTestKitReference, options.HealthPath, cancellationToken);
        var context = new PresetAcceptanceContext(root, Path.Combine(root, "build", "_build.csproj"), hosts, runner);

        if (options.AfterScaffold is not null)
        {
            await options.AfterScaffold(context, cancellationToken);
        }

        await BuildAsync(options, root, ["run", "--project", "build/_build.csproj", "-c", "Release", "--", "CheckLayering", "--skip"], cancellationToken);
        if (options.BeforeBuild is not null)
        {
            await options.BeforeBuild(context, cancellationToken);
        }

        var apiPort = await FreePorts.UseInEntryPointAsync(Path.Combine(Path.GetDirectoryName(hosts[AcceptanceHostKind.ContainerApi])!, "EntryPoint.cs"),
            cancellationToken);
        foreach (var project in new[] { hosts[AcceptanceHostKind.ContainerApi], hosts[AcceptanceHostKind.ContainerJob], runner })
        {
            await BuildAsync(options, root, ["build", project, "-c", "Release", "-p:TreatWarningsAsErrors=true"], cancellationToken);
        }

        using var parameterStore = new FakeParameterStore();
        var environment = HostEnvironment(options, parameterStore.Url);
        var jobPort = FreePorts.Next();
        var health = new Dictionary<AcceptanceHostKind, JsonElement>
        {
            [AcceptanceHostKind.ContainerApi] = await HealthProbe.ProbeAsync(hosts[AcceptanceHostKind.ContainerApi], apiPort, environment,
                options.HealthPath, options.HealthTimeout, cancellationToken),
            [AcceptanceHostKind.LambdaApi] = await LambdaRunner.InvokeAsync(runner, environment, cancellationToken),
            [AcceptanceHostKind.ContainerJob] = await HealthProbe.ProbeAsync(hosts[AcceptanceHostKind.ContainerJob], jobPort,
                new Dictionary<string, string>(environment) { ["PORT"] = jobPort.ToString() }, options.HealthPath, options.HealthTimeout, cancellationToken)
        };
        var paths = parameterStore.Paths;
        Verify(options, health, paths);
        return new PresetAcceptanceResult(health, paths);
    }

    private static async Task BuildAsync(PresetAcceptanceOptions options, string root, string[] arguments, CancellationToken cancellationToken)
    {
        using var buildLock = options.BuildLock is null ? null : await options.BuildLock(cancellationToken);
        await ProcessRunner.RunAsync(root, "dotnet", arguments, cancellationToken: cancellationToken);
    }

    private static string FindProject(string root, string name) =>
        Directory.EnumerateFiles(Path.Combine(root, "src"), $"{name}.csproj", SearchOption.AllDirectories).SingleOrDefault()
        ?? throw new PresetAcceptanceException($"The scaffolded project {name}.csproj was not found.");
}
