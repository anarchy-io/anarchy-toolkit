using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli;

/// <summary>
/// The generated files of the plug-and-play preset verification solution, with and without a preset. The end-to-end
/// <c>PresetVerificationTest</c> builds and runs the preset solution.
/// </summary>
public sealed partial class PresetScaffoldTest
{
    private const string Layers = """["Core","Infrastructure","Bootstrap","Apps"]""";
    private const string PresetPaths = "[\"/sample/${env:SAMPLE_STAGE}/orders\", \"/sample/shared\"]";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BootstrapAndScaffold_WritesTheLayoutNamespacesAndPresetOutput(bool withPreset)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-preset-scaffold-").FullName;
        try
        {
            var prompter = new ScriptedPrompter();
            var application = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, root);
            string[] bootstrap = withPreset
                ? ["bootstrap", "Shop", "--output", root, "--no-tests", "--preset", PresetDirectory()]
                : ["bootstrap", "Shop", "--output", root, "--no-tests",
                   "--root-namespace", "Acme.Orders", "--layering-layers", Layers, "--save-preferences"];
            application.Run(bootstrap, interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "api", "Orders", "--container"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            string[] lambdaArgs = withPreset
                ? ["scaffold", "api", "Payments", "--lambda-api", "--response-streaming"]
                : ["scaffold", "api", "Payments", "--lambda-api"];
            application.Run(lambdaArgs, interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "job", "Reports", "--container"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));

            foreach (var library in new[] { "Core", "Infrastructure", "Bootstrap" })
            {
                File.Exists(Path.Combine(root, "src", "Library", library, $"{library}.csproj")).Should().BeTrue(library);
            }

            Directory.Exists(Path.Combine(root, "src", "Library", "Runtime")).Should().BeFalse();
            AutomationPreferences.Read(root).Get<string[]>("layering.layers").Should().Equal("Core", "Infrastructure", "Bootstrap", "Apps");

            var api = Path.Combine(root, "src", "Apps", "Apis", "Orders");
            var lambdaApi = Path.Combine(root, "src", "Apps", "Apis", "Payments");
            var job = Path.Combine(root, "src", "Apps", "Jobs", "Reports");
            File.ReadAllText(Path.Combine(root, "src", "Library", "Core", "Core.csproj"))
                .Should().Contain("<RootNamespace>Acme.Orders.Library.Core</RootNamespace>");
            File.ReadAllText(Path.Combine(api, "Orders.csproj")).Should().Contain("<RootNamespace>Acme.Orders.Apps.Apis.Orders</RootNamespace>");
            File.ReadAllText(Path.Combine(root, "build", "Build.cs")).Should().Contain("namespace Acme.Orders.Build;");
            File.Exists(Path.Combine(api, "EntryPointLambda.cs")).Should().BeFalse();

            var lambda = File.ReadAllText(Path.Combine(lambdaApi, "EntryPointLambda.cs"));
            var streamingPath = Path.Combine(lambdaApi, "EntryPointLambdaStreaming.cs");
            ParameterStoreCallRegex().Count(lambda).Should().Be(1, "one Systems Manager call per entry point");
            if (!withPreset)
            {
                lambda.Should().Contain("optional: true");
                File.Exists(streamingPath).Should().BeFalse();
                return;
            }

            File.ReadAllText(streamingPath).Should().Contain("EntryPointLambdaStreaming : EntryPointLambda")
                .And.Contain("Acme.Orders.Apps.Apis.Payments::Acme.Orders.Apps.Apis.Payments.EntryPointLambdaStreaming::HttpApiV2HandlerAsync");

            // Bootstrap.Aws from the preset gives every host the configured Parameter Store paths.
            foreach (var entryPoint in new[] { Path.Combine(api, "EntryPoint.cs"), Path.Combine(lambdaApi, "EntryPointLambda.cs"), Path.Combine(job, "EntryPoint.cs") })
            {
                var text = File.ReadAllText(entryPoint);
                ParameterStoreCallRegex().Count(text).Should().Be(1, entryPoint);
                text.Should().Contain(PresetPaths, entryPoint).And.Contain("SAMPLE_PRESET_HOOK", entryPoint);
            }
            File.ReadAllText(Path.Combine(root, "nuget.config")).Should().Contain("https://nuget.sample.test/v3/index.json");
            File.Exists(Path.Combine(root, "src", "Library", "Bootstrap", "Preset", "SamplePresetModule.cs")).Should().BeTrue();
            File.ReadAllText(Path.Combine(root, "Directory.Build.local.props")).Should().Contain("<SamplePresetProps>applied</SamplePresetProps>");
            File.ReadAllText(Path.Combine(root, "Directory.Build.props")).Should().Contain("Directory.Build.local.props");
            File.ReadAllText(Path.Combine(root, "scripts", "make", "extra", "sample.mk")).Should().Contain("sample_preset:");
            File.ReadAllText(Path.Combine(root, "Makefile")).Should().Contain("make/extra/*.mk");
            var startups = Directory.EnumerateFiles(Path.Combine(root, "src", "Apps"), "*Startup.cs", SearchOption.AllDirectories).ToArray();
            startups.Should().HaveCount(3);
            foreach (var startup in startups)
            {
                File.ReadAllText(startup).Should().Contain(".UseModule<ModuleLibraryComposition>(Configuration, Environment)", startup);
            }

            File.ReadAllText(startups.Single(startup => startup.StartsWith(job, StringComparison.Ordinal))).Should().Contain(".AddHeartbeat()");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static string PresetDirectory([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "..", "..", "EndToEnd", "Automation", "Build", "Cli", "Presets", "Sample"));

    [GeneratedRegex("AddAwsSystemsManagerParameterStore\\(", RegexOptions.None, 1000)]
    private static partial Regex ParameterStoreCallRegex();
}
