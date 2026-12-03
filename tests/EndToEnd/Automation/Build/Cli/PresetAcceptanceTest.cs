using Anarchy.Toolkit.Automation.Build.Cli.Service;
using AwesomeAssertions;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

/// <summary>
/// The plug-and-play acceptance (G8): a bootstrapped and scaffolded solution builds, passes the layering check and
/// answers its health endpoint with no edits, with and without a preset. Toolkit packages are compiled from the
/// checked-out sources.
/// </summary>
public sealed class PresetAcceptanceTest
{
    private const string Layers = """["Core","Infrastructure","Bootstrap","Apps"]""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BootstrapAndScaffold_BuildsChecksLayeringAndAnswersHealth(bool withPreset)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-acceptance-").FullName;
        // macOS links /var to /private/var; relative project references need one spelling.
        if (root.StartsWith("/var/", StringComparison.Ordinal)) root = "/private" + root;
        try
        {
            var repository = FindRepository();
            var prompter = new ScriptedPrompter();
            var application = new ToolApplication(prompter, Fixture.ToolkitSolutionFixture.Versions, root);
            string[] bootstrap = withPreset
                ? ["bootstrap", "Shop", "--output", root, "--no-tests",
                   "--preset", Path.Combine(repository, "tests", "EndToEnd", "Automation", "Build", "Cli", "Presets", "Sample")]
                : ["bootstrap", "Shop", "--output", root, "--no-tests",
                   "--root-namespace", "Acme.Orders", "--layering-layers", Layers, "--save-preferences"];
            application.Run(bootstrap, interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "api", "Orders", "--container", "--lambda-api"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "job", "Reports", "--container"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));

            // The layout and namespaces.
            foreach (var library in new[] { "Core", "Infrastructure", "Bootstrap" })
                File.Exists(Path.Combine(root, "src", "Library", library, $"{library}.csproj")).Should().BeTrue(library);
            Directory.Exists(Path.Combine(root, "src", "Library", "Runtime")).Should().BeFalse();
            var api = Path.Combine(root, "src", "Apps", "Apis", "Orders");
            var job = Path.Combine(root, "src", "Apps", "Jobs", "Reports");
            (await File.ReadAllTextAsync(Path.Combine(root, "src", "Library", "Core", "Core.csproj"), Ct))
                .Should().Contain("<RootNamespace>Acme.Orders.Library.Core</RootNamespace>");
            (await File.ReadAllTextAsync(Path.Combine(api, "Orders.csproj"), Ct))
                .Should().Contain("<RootNamespace>Acme.Orders.Apps.Apis.Orders</RootNamespace>");
            (await File.ReadAllTextAsync(Path.Combine(root, "build", "Build.cs"), Ct)).Should().Contain("namespace Acme.Orders.Build;");

            var lambda = await File.ReadAllTextAsync(Path.Combine(api, "EntryPointLambda.cs"), Ct);
            Regex.Count(lambda, "AddAwsSystemsManagerParameterStore\\(").Should().Be(1, "one Systems Manager call per entry point");
            if (withPreset)
            {
                lambda.Should().Contain("[\"/sample/${env:SAMPLE_STAGE}/orders\", \"/sample/shared\"]");
                (await File.ReadAllTextAsync(Path.Combine(root, "nuget.config"), Ct)).Should().Contain("https://nuget.sample.test/v3/index.json");
                foreach (var startup in Directory.EnumerateFiles(Path.Combine(root, "src", "Apps"), "*Startup.cs", SearchOption.AllDirectories))
                    (await File.ReadAllTextAsync(startup, Ct)).Should().Contain(".UseModule<ModuleLibraryComposition>(Configuration, Environment)", startup);
            }

            // The layering check runs on the generated projects, before their toolkit packages become project references.
            await UseCheckedOutToolkitAsync(repository, Path.Combine(root, "build", "_build.csproj"));
            await RunAsync(root, "dotnet", "run", "--project", "build/_build.csproj", "-c", "Release", "--", "CheckLayering", "--skip");
            await UseCheckedOutToolkitAsync(repository, Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories).ToArray());
            foreach (var project in new[] { "src/Apps/Apis/Orders/Orders.csproj", "src/Apps/Jobs/Reports/Reports.csproj" })
                await RunAsync(root, "dotnet", "build", project, "-c", "Release", "-p:TreatWarningsAsErrors=true");

            // The local API host.
            var apiPort = FreePort();
            var entryPoint = Path.Combine(api, "EntryPoint.cs");
            var local = await File.ReadAllTextAsync(entryPoint, Ct);
            var ports = Regex.Match(local, "(\\d{4,5}), (?:PortSecure = )?(\\d{4,5})");
            await File.WriteAllTextAsync(entryPoint, local.Replace(ports.Groups[1].Value, apiPort.ToString(), StringComparison.Ordinal)
                .Replace(ports.Groups[2].Value, FreePort().ToString(), StringComparison.Ordinal), Ct);
            await RunAsync(root, "dotnet", "build", "src/Apps/Apis/Orders/Orders.csproj", "-c", "Release", "-p:TreatWarningsAsErrors=true");
            var apiHealth = await ProbeAsync(api, "Orders.csproj", apiPort, new Dictionary<string, string>());

            // The container job host (in-process health on PORT).
            var jobPort = FreePort();
            var jobHealth = await ProbeAsync(job, "Reports.csproj", jobPort, new Dictionary<string, string> { ["PORT"] = jobPort.ToString() });

            if (!withPreset)
            {
                apiHealth.GetProperty("status").GetString().Should().Be("healthy");
                jobHealth.GetProperty("status").GetString().Should().Be("healthy");
                return;
            }

            foreach (var (host, health, heartbeat) in new[] { ("api", apiHealth, false), ("job", jobHealth, true) })
            {
                health.GetProperty("recorder").GetString().Should().Be("SampleMetricRecorder", host);
                health.GetProperty("statsDClients").GetInt32().Should().Be(1, host);
                health.GetProperty("correlationHeader").GetString().Should().Be("X-Sample-Correlation-Id", host);
                health.GetProperty("writer").GetString().Should().Be("SampleHealthResponseWriter", host);
                health.GetProperty("heartbeat").GetBoolean().Should().Be(heartbeat, host);
                health.GetProperty("hook").GetString().Should().Be("ran", host);
            }
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    // Toolkit package references become project references to the checked-out sources.
    private static async Task UseCheckedOutToolkitAsync(string repository, params string[] projects)
    {
        foreach (var project in projects)
        {
            var content = Regex.Replace(await File.ReadAllTextAsync(project, Ct),
                "<PackageReference Include=\"Anarchy\\.Toolkit\\.([^\"]+)\" />",
                match => $"<ProjectReference Include=\"{Path.Combine(repository, "src", match.Groups[1].Value, match.Groups[1].Value + ".csproj")}\" />");
            await File.WriteAllTextAsync(project, content, Ct);
        }
    }

    private static async Task<JsonElement> ProbeAsync(string directory, string project, int port, IReadOnlyDictionary<string, string> environment)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "run", "--project", project, "-c", "Release", "--no-build" }) start.ArgumentList.Add(argument);
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        foreach (var (name, value) in environment) start.Environment[name] = value;
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {project}.");
        var output = process.StandardOutput.ReadToEndAsync(Ct);
        var errors = process.StandardError.ReadToEndAsync(Ct);
        try
        {
            using var client = new HttpClient(new HttpClientHandler {
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            });
            var deadline = DateTime.UtcNow.AddMinutes(2);
            while (true)
            {
                try
                {
                    using var response = await client.GetAsync($"http://localhost:{port}/health/instance", Ct);
                    response.StatusCode.Should().Be(HttpStatusCode.OK);
                    using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
                    return document.RootElement.Clone();
                }
                catch (HttpRequestException) when (DateTime.UtcNow < deadline && !process.HasExited)
                {
                    await Task.Delay(500, Ct);
                }
                catch (HttpRequestException exception)
                {
                    process.Kill(entireProcessTree: true);
                    throw new InvalidOperationException($"{project} did not answer: {await output}\n{await errors}", exception);
                }
            }
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(Ct);
        }
    }

    private static async Task RunAsync(string directory, string command, params string[] arguments)
    {
        using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(TestContext.Current.CancellationToken);
        var start = new ProcessStartInfo(command) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {command}.");
        var output = process.StandardOutput.ReadToEndAsync(Ct);
        var errors = process.StandardError.ReadToEndAsync(Ct);
        await process.WaitForExitAsync(Ct);
        process.ExitCode.Should().Be(0, $"{command} {string.Join(' ', arguments)}: {await output}\n{await errors}");
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string FindRepository()
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Anarchy.Toolkit.sln"))) return directory.FullName;
        throw new InvalidOperationException("The toolkit solution was not found.");
    }
}
