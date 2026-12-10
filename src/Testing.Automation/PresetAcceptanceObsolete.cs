using System.Text.Json;

namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>The kind of a host the verification run scaffolds and probes.</summary>
[Obsolete("Use PresetHostKind.")]
public enum AcceptanceHostKind
{
    /// <summary>A container API.</summary>
    ContainerApi = PresetHostKind.ContainerApi,

    /// <summary>A Lambda API.</summary>
    LambdaApi = PresetHostKind.LambdaApi,

    /// <summary>A container job.</summary>
    ContainerJob = PresetHostKind.ContainerJob
}

/// <summary>The generated solution, handed to the run's hooks.</summary>
/// <param name="Root">The solution folder.</param>
/// <param name="BuildProject">The solution's <c>build/_build.csproj</c>.</param>
/// <param name="Hosts">The project of each scaffolded host.</param>
/// <param name="LambdaRunnerProject">The local Lambda runner project.</param>
[Obsolete("Use PresetVerificationContext.")]
public sealed record PresetAcceptanceContext(string Root, string BuildProject, IReadOnlyDictionary<AcceptanceHostKind, string> Hosts, string LambdaRunnerProject);

/// <summary>A step or base assertion of a preset verification run failed.</summary>
[Obsolete("Use PresetVerificationException.")]
public sealed class PresetAcceptanceException : Exception
{
    /// <summary>Creates the exception with its message.</summary>
    public PresetAcceptanceException(string message) : base(message)
    {
    }

    /// <summary>Creates the exception with its message and cause.</summary>
    public PresetAcceptanceException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>The health body of each host and the Parameter Store paths they requested.</summary>
[Obsolete("Use PresetVerificationResult.")]
public sealed record PresetAcceptanceResult(IReadOnlyDictionary<AcceptanceHostKind, JsonElement> Health, IReadOnlyCollection<string> ParameterStorePaths);

/// <summary>The inputs of a <see cref="PresetAcceptanceRun"/>.</summary>
[Obsolete("Use PresetVerificationOptions.")]
public sealed class PresetAcceptanceOptions
{
    /// <summary>The preset: a folder containing <c>anarchy-preset.json</c>, or a package ID with an optional <c>@version</c>.</summary>
    public required string Preset { get; init; }

    /// <summary>The bootstrapped solution name.</summary>
    public string SolutionName { get; init; } = "Shop";

    /// <summary>Extra <c>bootstrap</c> arguments.</summary>
    public IReadOnlyList<string> BootstrapArguments { get; init; } = [];

    /// <summary>Extra arguments passed to every <c>scaffold</c> command.</summary>
    public IReadOnlyList<string> ScaffoldArguments { get; init; } = [];

    /// <summary>The environment variables of every host.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>The Parameter Store paths the hosts must request, together.</summary>
    public IReadOnlyList<string> ExpectedParameterStorePaths { get; init; } = [];

    /// <summary>Preset-specific checks of each host's health body.</summary>
    public Action<AcceptanceHostKind, JsonElement>? VerifyHost { get; init; }

    /// <summary>Runs the CLI; defaults to the installed <c>anarchy-toolkit</c> tool.</summary>
    public ToolkitCliCommand Cli { get; init; } = ToolkitCli.Process();

    /// <summary>Runs after scaffolding, before <c>CheckLayering</c>.</summary>
    public Func<PresetAcceptanceContext, CancellationToken, Task>? AfterScaffold { get; init; }

    /// <summary>Runs after <c>CheckLayering</c>, before the hosts and the Lambda runner are built.</summary>
    public Func<PresetAcceptanceContext, CancellationToken, Task>? BeforeBuild { get; init; }

    /// <summary>Serializes the builds when several runs share project outputs.</summary>
    public Func<CancellationToken, Task<IDisposable>>? BuildLock { get; init; }

    /// <summary>The MSBuild item that references the Lambda test kit from the runner.</summary>
    public string LambdaRunnerTestKitReference { get; init; } = Helpers.LambdaRunner.DefaultTestKitReference;

    /// <summary>The container API name.</summary>
    public string ContainerApiName { get; init; } = "Orders";

    /// <summary>The Lambda API name.</summary>
    public string LambdaApiName { get; init; } = "Payments";

    /// <summary>The container job name.</summary>
    public string ContainerJobName { get; init; } = "Reports";

    /// <summary>The health path probed on every host.</summary>
    public string HealthPath { get; init; } = Helpers.HealthProbe.InstancePath;

    /// <summary>How long a host may take to answer.</summary>
    public TimeSpan HealthTimeout { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>The solution folder; a new temporary folder, deleted afterwards, when not set.</summary>
    public string? Root { get; init; }
}

/// <summary>The former name of <see cref="PresetVerificationRun"/>.</summary>
[Obsolete("Use PresetVerificationRun.")]
public static class PresetAcceptanceRun
{
    /// <summary>Runs the verification with <paramref name="options"/>.</summary>
    /// <exception cref="PresetAcceptanceException">A step or base assertion failed.</exception>
    public static async Task<PresetAcceptanceResult> RunAsync(PresetAcceptanceOptions options, CancellationToken cancellationToken = default)
    {
        var converted = new PresetVerificationOptions
        {
            Preset = options.Preset,
            SolutionName = options.SolutionName,
            BootstrapArguments = options.BootstrapArguments,
            ScaffoldArguments = options.ScaffoldArguments,
            Environment = options.Environment,
            ExpectedParameterStorePaths = options.ExpectedParameterStorePaths,
            VerifyHost = options.VerifyHost is null ? null : (kind, body) => options.VerifyHost((AcceptanceHostKind)kind, body),
            Cli = options.Cli,
            AfterScaffold = options.AfterScaffold is null ? null : (context, token) => options.AfterScaffold(Convert(context), token),
            BeforeBuild = options.BeforeBuild is null ? null : (context, token) => options.BeforeBuild(Convert(context), token),
            BuildLock = options.BuildLock,
            LambdaRunnerTestKitReference = options.LambdaRunnerTestKitReference,
            ContainerApiName = options.ContainerApiName,
            LambdaApiName = options.LambdaApiName,
            ContainerJobName = options.ContainerJobName,
            HealthPath = options.HealthPath,
            HealthTimeout = options.HealthTimeout,
            Root = options.Root
        };
        try
        {
            var result = await PresetVerificationRun.RunAsync(converted, cancellationToken);
            return new PresetAcceptanceResult(result.Health.ToDictionary(pair => (AcceptanceHostKind)pair.Key, pair => pair.Value), result.ParameterStorePaths);
        }
        catch (PresetVerificationException exception)
        {
            throw new PresetAcceptanceException(exception.Message, exception);
        }
    }

    /// <summary>Creates a temporary folder whose path has one spelling.</summary>
    public static string TemporaryRoot(string prefix) => PresetVerificationRun.TemporaryRoot(prefix);

    private static PresetAcceptanceContext Convert(PresetVerificationContext context) => new(context.Root, context.BuildProject,
        context.Hosts.ToDictionary(pair => (AcceptanceHostKind)pair.Key, pair => pair.Value), context.LambdaRunnerProject);
}
