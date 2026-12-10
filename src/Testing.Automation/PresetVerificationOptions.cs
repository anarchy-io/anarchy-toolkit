using Anarchy.Toolkit.Testing.Automation.Helpers;
using System.Text.Json;

namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>The inputs of a <see cref="PresetVerificationRun"/>.</summary>
public sealed class PresetVerificationOptions
{
    /// <summary>The preset: a folder containing <c>anarchy-preset.json</c>, or a package ID with an optional <c>@version</c>.</summary>
    public required string Preset { get; init; }

    /// <summary>The bootstrapped solution name.</summary>
    public string SolutionName { get; init; } = "Shop";

    /// <summary>Extra <c>bootstrap</c> arguments. <c>--no-tests</c> is always passed.</summary>
    public IReadOnlyList<string> BootstrapArguments { get; init; } = [];

    /// <summary>Extra arguments passed to every <c>scaffold</c> command.</summary>
    public IReadOnlyList<string> ScaffoldArguments { get; init; } = [];

    /// <summary>
    /// The environment variables of every host. The run adds <c>AWS_ENDPOINT_URL_SSM</c> (the fake endpoint), test AWS
    /// credentials and region when missing, and <c>PORT</c> for the container API and the job.
    /// </summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>The Parameter Store paths the hosts must request, together; order and repeats are ignored.</summary>
    public IReadOnlyList<string> ExpectedParameterStorePaths { get; init; } = [];

    /// <summary>Preset-specific checks of each host's health body, run after the base <c>status: healthy</c> check.</summary>
    public Action<PresetHostKind, JsonElement>? VerifyHost { get; init; }

    /// <summary>Runs the CLI; defaults to the installed <c>anarchy-toolkit</c> tool.</summary>
    public ToolkitCliCommand Cli { get; init; } = ToolkitCli.Process();

    /// <summary>Runs after scaffolding, before <c>CheckLayering</c>.</summary>
    public Func<PresetVerificationContext, CancellationToken, Task>? AfterScaffold { get; init; }

    /// <summary>Runs after <c>CheckLayering</c>, before the hosts and the Lambda runner are built.</summary>
    public Func<PresetVerificationContext, CancellationToken, Task>? BeforeBuild { get; init; }

    /// <summary>Serializes the builds when several runs share project outputs; returns the lock to release.</summary>
    public Func<CancellationToken, Task<IDisposable>>? BuildLock { get; init; }

    /// <summary>The MSBuild item that references the Lambda test kit from the runner.</summary>
    public string LambdaRunnerTestKitReference { get; init; } = LambdaRunner.DefaultTestKitReference;

    /// <summary>The container API name.</summary>
    public string ContainerApiName { get; init; } = "Orders";

    /// <summary>The Lambda API name.</summary>
    public string LambdaApiName { get; init; } = "Payments";

    /// <summary>The container job name.</summary>
    public string ContainerJobName { get; init; } = "Reports";

    /// <summary>The health path probed on every host.</summary>
    public string HealthPath { get; init; } = HealthProbe.InstancePath;

    /// <summary>
    /// More health paths probed on every host; each body goes to <see cref="VerifyHost"/> after the base
    /// <c>status: healthy</c> check of <see cref="HealthPath"/>.
    /// </summary>
    public IReadOnlyList<string> AdditionalHealthPaths { get; init; } = [];

    /// <summary>How long a host may take to answer.</summary>
    public TimeSpan HealthTimeout { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>The solution folder; a new temporary folder, deleted afterwards, when not set.</summary>
    public string? Root { get; init; }
}
