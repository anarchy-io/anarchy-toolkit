using Anarchy.Toolkit.Testing.Automation.Helpers;
using System.Text.Json;

namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>The health body of each host and the Parameter Store paths they requested.</summary>
/// <param name="Health">The body of each host's health path.</param>
/// <param name="ParameterStorePaths">The Parameter Store paths the hosts requested.</param>
/// <param name="AdditionalHealth">The body of each host's additional health paths, by path.</param>
public sealed record PresetVerificationResult(
    IReadOnlyDictionary<PresetHostKind, JsonElement> Health,
    IReadOnlyCollection<string> ParameterStorePaths,
    IReadOnlyDictionary<PresetHostKind, IReadOnlyDictionary<string, JsonElement>>? AdditionalHealth = null);

/// <summary>
/// The preset verification run: bootstraps a solution with the preset into a folder, scaffolds a container API, a Lambda
/// API and a container job, runs <c>CheckLayering</c>, builds every host in Release with warnings as errors, then
/// probes each host's health against a fake Systems Manager endpoint. Every host must answer <c>healthy</c> and the
/// requested Parameter Store paths must equal the expected ones; preset-specific checks go in
/// <see cref="PresetVerificationOptions.VerifyHost"/>.
/// </summary>
public static class PresetVerificationRun
{
    private const int LaunchAttempts = 3;

    /// <summary>Runs the verification with <paramref name="options"/>.</summary>
    /// <exception cref="PresetVerificationException">A step or base assertion failed.</exception>
    public static async Task<PresetVerificationResult> RunAsync(PresetVerificationOptions options, CancellationToken cancellationToken = default)
    {
        var root = options.Root is null ? TemporaryRoot("anarchy-preset-verification-") : Path.GetFullPath(options.Root);
        Directory.CreateDirectory(root);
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

    internal static IReadOnlyList<string> BootstrapArguments(PresetVerificationOptions options, string root) =>
        ["bootstrap", options.SolutionName, "--output", root, "--no-tests", "--preset", options.Preset, .. options.BootstrapArguments];

    internal static IReadOnlyList<IReadOnlyList<string>> ScaffoldArguments(PresetVerificationOptions options) =>
    [
        ["scaffold", "api", options.ContainerApiName, "--container", .. options.ScaffoldArguments],
        ["scaffold", "api", options.LambdaApiName, "--lambda-api", .. options.ScaffoldArguments],
        ["scaffold", "job", options.ContainerJobName, "--container", .. options.ScaffoldArguments]
    ];

    internal static IReadOnlyDictionary<string, string> ContainerEnvironment(IReadOnlyDictionary<string, string> environment, int port) =>
        new Dictionary<string, string>(environment) { ["PORT"] = port.ToString() };

    internal static Dictionary<string, string> HostEnvironment(PresetVerificationOptions options, string parameterStoreUrl)
    {
        var environment = new Dictionary<string, string>(options.Environment) { ["AWS_ENDPOINT_URL_SSM"] = parameterStoreUrl };
        environment.TryAdd("AWS_REGION", "eu-west-1");
        environment.TryAdd("AWS_ACCESS_KEY_ID", "test");
        environment.TryAdd("AWS_SECRET_ACCESS_KEY", "test");
        return environment;
    }

    internal static void Verify(PresetVerificationOptions options, IReadOnlyDictionary<PresetHostKind, JsonElement> health,
        IReadOnlyCollection<string> recordedPaths, IReadOnlyDictionary<PresetHostKind, IReadOnlyDictionary<string, JsonElement>>? additionalHealth = null)
    {
        foreach (var (kind, body) in health)
        {
            var status = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("status", out var value) ? value.ToString() : null;
            if (status != "healthy")
            {
                throw new PresetVerificationException($"{kind} is not healthy: {body}");
            }

            options.VerifyHost?.Invoke(kind, body);
            if (additionalHealth?.TryGetValue(kind, out var additional) == true)
            {
                foreach (var extra in additional.Values)
                {
                    options.VerifyHost?.Invoke(kind, extra);
                }
            }
        }

        if (!PathsMatch(options.ExpectedParameterStorePaths, recordedPaths))
        {
            throw new PresetVerificationException(
                $"Expected Parameter Store paths [{string.Join(", ", options.ExpectedParameterStorePaths)}] but the hosts requested [{string.Join(", ", recordedPaths)}].");
        }
    }

    internal static bool PathsMatch(IEnumerable<string> expected, IEnumerable<string> recorded) =>
        new HashSet<string>(expected, StringComparer.Ordinal).SetEquals(recorded);

    private static async Task<PresetVerificationResult> RunInAsync(string root, PresetVerificationOptions options, CancellationToken cancellationToken)
    {
        await options.Cli(root, BootstrapArguments(options, root), cancellationToken);
        foreach (var arguments in ScaffoldArguments(options))
        {
            await options.Cli(root, arguments, cancellationToken);
        }

        var hosts = new Dictionary<PresetHostKind, string>
        {
            [PresetHostKind.ContainerApi] = FindProject(root, options.ContainerApiName),
            [PresetHostKind.LambdaApi] = FindProject(root, options.LambdaApiName),
            [PresetHostKind.ContainerJob] = FindProject(root, options.ContainerJobName)
        };
        var runner = await LambdaRunner.WriteAsync(Path.Combine(root, "runner"), hosts[PresetHostKind.LambdaApi],
            options.LambdaRunnerTestKitReference, options.HealthPath, cancellationToken);
        var context = new PresetVerificationContext(root, Path.Combine(root, "build", "_build.csproj"), hosts, runner);

        if (options.AfterScaffold is not null)
        {
            await options.AfterScaffold(context, cancellationToken);
        }

        await BuildAsync(options, root, ["run", "--project", "build/_build.csproj", "-c", "Release", "--", "CheckLayering", "--skip"], cancellationToken);
        if (options.BeforeBuild is not null)
        {
            await options.BeforeBuild(context, cancellationToken);
        }

        var apiEntryPoint = Path.Combine(Path.GetDirectoryName(hosts[PresetHostKind.ContainerApi])!, "EntryPoint.cs");
        var apiPort = await FreePorts.UseInEntryPointAsync(apiEntryPoint, cancellationToken);
        foreach (var project in new[] { hosts[PresetHostKind.ContainerApi], hosts[PresetHostKind.ContainerJob], runner })
        {
            await BuildHostAsync(project);
        }

        using var parameterStore = new FakeParameterStore();
        var environment = HostEnvironment(options, parameterStore.Url);
        var apiPaths = AllPaths(options);
        var api = await LaunchOnFreePortAsync(apiPort, port => ProbeAsync(PresetHostKind.ContainerApi, port), async () => {
            // The API's ports are compiled into its entry point, so moving it needs a rebuild.
            var moved = await FreePorts.UseInEntryPointAsync(apiEntryPoint, cancellationToken);
            await BuildHostAsync(hosts[PresetHostKind.ContainerApi]);
            return moved;
        });
        var lambda = new Dictionary<string, JsonElement>();
        foreach (var path in apiPaths)
        {
            lambda[path] = await LambdaRunner.InvokeAsync(runner, environment, path, cancellationToken);
        }

        var job = await LaunchOnFreePortAsync(FreePorts.Next(), port => ProbeAsync(PresetHostKind.ContainerJob, port),
            () => Task.FromResult(FreePorts.Next()));
        var byHost = new Dictionary<PresetHostKind, IReadOnlyDictionary<string, JsonElement>>
        {
            [PresetHostKind.ContainerApi] = api,
            [PresetHostKind.LambdaApi] = lambda,
            [PresetHostKind.ContainerJob] = job
        };
        var health = byHost.ToDictionary(pair => pair.Key, pair => pair.Value[options.HealthPath]);
        var additional = byHost.ToDictionary(pair => pair.Key,
            pair => (IReadOnlyDictionary<string, JsonElement>)pair.Value.Where(entry => entry.Key != options.HealthPath).ToDictionary());
        var paths = parameterStore.Paths;
        Verify(options, health, paths, additional);
        return new PresetVerificationResult(health, paths, additional);

        Task BuildHostAsync(string project) =>
            BuildAsync(options, root, ["build", project, "-c", "Release", "-p:TreatWarningsAsErrors=true"], cancellationToken);

        Task<IReadOnlyDictionary<string, JsonElement>> ProbeAsync(PresetHostKind kind, int port) =>
            HealthProbe.ProbePathsAsync(hosts[kind], port, ContainerEnvironment(environment, port), apiPaths, options.HealthTimeout,
                cancellationToken);
    }

    // Runs launch on port, moving to another port when that one is taken before or while the host starts.
    internal static async Task<T> LaunchOnFreePortAsync<T>(int port, Func<int, Task<T>> launch, Func<Task<int>> movePort,
        Func<int, bool>? isFree = null)
    {
        var retriesRemaining = LaunchAttempts - 1;
        while (true)
        {
            try
            {
                if (!(isFree ?? FreePorts.IsFree)(port))
                {
                    throw new PresetVerificationException($"Port {port} is not available: address already in use.");
                }

                return await launch(port);
            }
            catch (PresetVerificationException exception) when (retriesRemaining > 0
                && exception.Message.Contains("address already in use", StringComparison.OrdinalIgnoreCase))
            {
                retriesRemaining--;
                port = await movePort();
            }
        }
    }

    private static IReadOnlyList<string> AllPaths(PresetVerificationOptions options) => [options.HealthPath, .. options.AdditionalHealthPaths];

    private static async Task BuildAsync(PresetVerificationOptions options, string root, string[] arguments, CancellationToken cancellationToken)
    {
        using var buildLock = options.BuildLock is null ? null : await options.BuildLock(cancellationToken);
        await ProcessRunner.RunAsync(root, "dotnet", arguments, cancellationToken: cancellationToken);
    }

    private static string FindProject(string root, string name) =>
        Directory.EnumerateFiles(Path.Combine(root, "src"), $"{name}.csproj", SearchOption.AllDirectories).SingleOrDefault()
        ?? throw new PresetVerificationException($"The scaffolded project {name}.csproj was not found.");
}
