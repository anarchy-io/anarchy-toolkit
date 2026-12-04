using Anarchy.Toolkit.Automation.Build.Cli.Service;
using AwesomeAssertions;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

/// <summary>
/// The plug-and-play acceptance (G8): a bootstrapped and scaffolded solution builds, passes the layering check and
/// answers its health endpoint with no edits. Toolkit packages are compiled from the checked-out sources. The generated
/// files themselves are covered by the unit <c>PresetScaffoldTest</c>.
/// </summary>
public sealed partial class PresetAcceptanceTest
{
    private const string Stage = "acceptance";
    private static readonly string[] ParameterStorePaths = [$"/sample/{Stage}/orders", "/sample/shared"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PresetSolution_BuildsChecksLayeringAndEveryHostAnswersHealthWithItsParameterStore()
    {
        var root = TemporaryRoot("anarchy-acceptance-");
        using var parameterStore = new FakeParameterStore();
        try
        {
            var repository = FindRepository();
            var prompter = new ScriptedPrompter();
            var application = new ToolApplication(prompter, Fixture.ToolkitSolutionFixture.Versions, root);
            application.Run(["bootstrap", "Shop", "--output", root, "--no-tests",
                    "--preset", Path.Combine(repository, "tests", "EndToEnd", "Automation", "Build", "Cli", "Presets", "Sample")],
                interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "api", "Orders", "--container"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "api", "Payments", "--lambda-api"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "job", "Reports", "--container"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));

            // The layering check runs on the generated projects, before their toolkit packages become project references.
            await UseCheckedOutToolkitAsync(repository, Path.Combine(root, "build", "_build.csproj"));
            await RunAsync(root, "dotnet", "run", "--project", "build/_build.csproj", "-c", "Release", "--", "CheckLayering", "--skip");
            await UseCheckedOutToolkitAsync(repository, Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories).ToArray());

            var api = Path.Combine(root, "src", "Apps", "Apis", "Orders");
            var apiPort = await UseFreePortsAsync(Path.Combine(api, "EntryPoint.cs"));
            var runner = await WriteLambdaRunnerAsync(root, repository, "Acme.Orders.Apps.Apis.Payments",
                Path.Combine(root, "src", "Apps", "Apis", "Payments", "Payments.csproj"));
            foreach (var project in new[] { Path.Combine(api, "Orders.csproj"), "src/Apps/Jobs/Reports/Reports.csproj", runner })
            {
                await RunAsync(root, "dotnet", "build", project, "-c", "Release", "-p:TreatWarningsAsErrors=true");
            }

            // A remote environment, so every host adds its Systems Manager sources, served by the fake endpoint.
            var environment = new Dictionary<string, string>
            {
                ["DOTNET_ENVIRONMENT"] = "Testing",
                ["ASPNETCORE_ENVIRONMENT"] = "Testing",
                ["SAMPLE_STAGE"] = Stage,
                ["AWS_ENDPOINT_URL_SSM"] = parameterStore.Url,
                ["AWS_REGION"] = "eu-west-1",
                ["AWS_ACCESS_KEY_ID"] = "test",
                ["AWS_SECRET_ACCESS_KEY"] = "test"
            };
            var hosts = new List<(string Host, JsonElement Health, bool Heartbeat)> {
                ("api", await ProbeAsync(api, "Orders.csproj", apiPort, environment), false)
            };
            var jobPort = FreePort();
            hosts.Add(("job", await ProbeAsync(Path.Combine(root, "src", "Apps", "Jobs", "Reports"), "Reports.csproj", jobPort,
                new Dictionary<string, string>(environment) { ["PORT"] = jobPort.ToString() }), true));
            hosts.Add(("lambda", await RunLambdaAsync(Path.GetDirectoryName(runner)!, environment), false));

            foreach (var (host, health, heartbeat) in hosts)
            {
                health.GetProperty("status").GetString().Should().Be("healthy", host);
                health.GetProperty("recorder").GetString().Should().Be("SampleMetricRecorder", host);
                health.GetProperty("statsDClients").GetInt32().Should().Be(1, host);
                health.GetProperty("correlationHeader").GetString().Should().Be("X-Sample-Correlation-Id", host);
                health.GetProperty("writer").GetString().Should().Be("SampleHealthResponseWriter", host);
                health.GetProperty("heartbeat").GetBoolean().Should().Be(heartbeat, host);
                health.GetProperty("hook").GetString().Should().Be("ran", host);
                health.GetProperty("parameterStoreSources").GetInt32().Should().Be(ParameterStorePaths.Length, host);
            }
            parameterStore.Paths.Distinct().Should().BeEquivalentTo(ParameterStorePaths);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task SolutionWithoutPreset_ApiAndJobAnswerHealth()
    {
        var root = TemporaryRoot("anarchy-acceptance-default-");
        try
        {
            var repository = FindRepository();
            var prompter = new ScriptedPrompter();
            var application = new ToolApplication(prompter, Fixture.ToolkitSolutionFixture.Versions, root);
            application.Run(["bootstrap", "Shop", "--output", root, "--no-tests"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "api", "Orders", "--container"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            application.Run(["scaffold", "job", "Reports", "--container"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            await UseCheckedOutToolkitAsync(repository, Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories).ToArray());

            var api = Directory.EnumerateFiles(Path.Combine(root, "src"), "Orders.csproj", SearchOption.AllDirectories).Single();
            var job = Directory.EnumerateFiles(Path.Combine(root, "src"), "Reports.csproj", SearchOption.AllDirectories).Single();
            var apiPort = await UseFreePortsAsync(Path.Combine(Path.GetDirectoryName(api)!, "EntryPoint.cs"));
            foreach (var project in new[] { api, job })
            {
                await RunAsync(root, "dotnet", "build", project, "-c", "Release", "-p:TreatWarningsAsErrors=true");
            }

            var local = new Dictionary<string, string> { ["DOTNET_ENVIRONMENT"] = "Development", ["ASPNETCORE_ENVIRONMENT"] = "Development" };
            (await ProbeAsync(Path.GetDirectoryName(api)!, "Orders.csproj", apiPort, local)).GetProperty("status").GetString().Should().Be("healthy");
            var jobPort = FreePort();
            (await ProbeAsync(Path.GetDirectoryName(job)!, "Reports.csproj", jobPort, new Dictionary<string, string>(local) { ["PORT"] = jobPort.ToString() }))
                .GetProperty("status").GetString().Should().Be("healthy");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    // macOS links /var to /private/var; relative project references need one spelling.
    private static string TemporaryRoot(string prefix)
    {
        var root = Directory.CreateTempSubdirectory(prefix).FullName;
        return root.StartsWith("/var/", StringComparison.Ordinal) ? "/private" + root : root;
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

    // The local web host listens on the ports written into its entry point; returns the new insecure port.
    private static async Task<int> UseFreePortsAsync(string entryPoint)
    {
        var port = FreePort();
        var text = await File.ReadAllTextAsync(entryPoint, Ct);
        var ports = PortsRegex().Match(text);
        await File.WriteAllTextAsync(entryPoint, text.Replace(ports.Groups[1].Value, port.ToString(), StringComparison.Ordinal)
            .Replace(ports.Groups[2].Value, FreePort().ToString(), StringComparison.Ordinal), Ct);
        return port;
    }

    // A console project that invokes the Lambda entry point in process and prints the health body.
    private static async Task<string> WriteLambdaRunnerAsync(string root, string repository, string @namespace, string project)
    {
        var runner = Path.Combine(root, "runner");
        Directory.CreateDirectory(runner);
        var path = Path.Combine(runner, "Runner.csproj");
        await File.WriteAllTextAsync(path, $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Exe</OutputType>
                <ImplicitUsings>enable</ImplicitUsings>
                <Nullable>enable</Nullable>
                <GenerateDocumentationFile>false</GenerateDocumentationFile>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="{project}" />
                <ProjectReference Include="{Path.Combine(repository, "src", "Testing.Runtime.Web.Aws", "Testing.Runtime.Web.Aws.csproj")}" />
              </ItemGroup>
            </Project>
            """, Ct);
        await File.WriteAllTextAsync(Path.Combine(runner, "Program.cs"), $$"""
            using Anarchy.Toolkit.Testing.Runtime.Web.Aws;
            using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.Anarchy.Toolkit.Runtime.Web.Aws;
            using {{@namespace}};

            using var request = new HttpRequestMessage(HttpMethod.Get, "/health/instance");
            var response = await new EntryPointLambda().InvokeAsync(request, LambdaTrigger.RestApi);
            if (response.StatusCode != 200)
                throw new InvalidOperationException($"{response.StatusCode} {response.Body}");
            Console.WriteLine(response.Body);
            """, Ct);
        return path;
    }

    private static async Task<JsonElement> RunLambdaAsync(string runner, IReadOnlyDictionary<string, string> environment)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = runner, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "run", "--project", "Runner.csproj", "-c", "Release", "--no-build" })
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the Lambda runner.");
        var output = process.StandardOutput.ReadToEndAsync(Ct);
        var errors = process.StandardError.ReadToEndAsync(Ct);
        await process.WaitForExitAsync(Ct);
        process.ExitCode.Should().Be(0, $"{await output}\n{await errors}");
        var body = (await output).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[^1];
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private static async Task<JsonElement> ProbeAsync(string directory, string project, int port, IReadOnlyDictionary<string, string> environment)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "run", "--project", project, "-c", "Release", "--no-build" })
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {project}.");
        var output = process.StandardOutput.ReadToEndAsync(Ct);
        var errors = process.StandardError.ReadToEndAsync(Ct);
        try
        {
            using var client = new HttpClient(new HttpClientHandler
            {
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
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            await process.WaitForExitAsync(Ct);
        }
    }

    private static async Task RunAsync(string directory, string command, params string[] arguments)
    {
        using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(TestContext.Current.CancellationToken);
        var start = new ProcessStartInfo(command) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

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
        {
            if (File.Exists(Path.Combine(directory.FullName, "Anarchy.Toolkit.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("The toolkit solution was not found.");
    }

    /// <summary>Answers Systems Manager <c>GetParametersByPath</c> with no parameters and records the requested paths.</summary>
    private sealed class FakeParameterStore : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly ConcurrentQueue<string> _paths = new();

        public FakeParameterStore()
        {
            Url = $"http://localhost:{FreePort()}/";
            _listener.Prefixes.Add(Url);
            _listener.Start();
            _ = Task.Run(ServeAsync);
        }

        public string Url { get; }

        public IReadOnlyCollection<string> Paths => _paths.ToArray();

        public void Dispose() => _listener.Close();

        private async Task ServeAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
                {
                    return;
                }

                using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
                using (var document = JsonDocument.Parse(await reader.ReadToEndAsync()))
                {
                    if (document.RootElement.TryGetProperty("Path", out var path))
                    {
                        _paths.Enqueue(path.GetString()!);
                    }
                }

                var body = Encoding.UTF8.GetBytes("""{"Parameters":[]}""");
                context.Response.ContentType = "application/x-amz-json-1.1";
                context.Response.ContentLength64 = body.Length;
                await context.Response.OutputStream.WriteAsync(body);
                context.Response.Close();
            }
        }
    }

    [GeneratedRegex("<PackageReference Include=\"Anarchy\\.Toolkit\\.([^\"]+)\" />", RegexOptions.None, 1000)]
    private static partial Regex PackageReferenceRegex();

    [GeneratedRegex("(\\d{4,5}), (?:PortSecure = )?(\\d{4,5})", RegexOptions.None, 1000)]
    private static partial Regex PortsRegex();
}
