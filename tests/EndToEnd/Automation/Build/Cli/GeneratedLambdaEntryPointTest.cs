using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

/// <summary>Builds and invokes a generated Lambda API against the checked-out toolkit.</summary>
public sealed class GeneratedLambdaEntryPointTest
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LambdaApi_BuildsAndServesHealthThroughEveryTriggerWithPresetHook()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-lambda-entrypoint-").FullName;
        try
        {
            // Resolve every directory component so MSBuild does not mix macOS /var (or /tmp) aliases with /private paths.
            root = PhysicalPath(root);
            var repository = PhysicalPath(FindRepository());
            var api = Path.Combine(root, "Orders");
            var runner = Path.Combine(root, "Runner");
            Directory.CreateDirectory(api);
            Directory.CreateDirectory(runner);
            // A bootstrapped solution's Directory.Build.props keeps NuGet advisories warnings under TreatWarningsAsErrors.
            await File.WriteAllTextAsync(Path.Combine(root, "Directory.Build.props"), """
                <Project>
                  <PropertyGroup>
                    <WarningsNotAsErrors>$(WarningsNotAsErrors);NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>
                  </PropertyGroup>
                </Project>
                """, Ct);
            var app = new ApplicationSpec(ApplicationKind.Api, "Orders") { ApiLambda = true, ResponseStreaming = true, Swagger = false };
            var context = new ApplicationContext(app, "Orders", "App.Orders", null, (5000, 5001), null)
            {
                LayeringMode = LayeringMode.Folder,
                Extras = new ScaffoldExtras
                {
                    HostBuilderHooks = new PresetCode { Lines = ["TestHook.Configure(builder)"] }
                }
            };

            foreach (var (path, content) in ApplicationTemplates.Render(context))
            {
                var destination = Path.Combine(api, path);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                var actual = path.EndsWith(".csproj", StringComparison.Ordinal)
                    ? app.PackageIds.Aggregate(content, (project, packageId) => {
                        var projectName = packageId["Anarchy.Toolkit.".Length..];
                        return project.Replace($"<PackageReference Include=\"{packageId}\" />",
                            $"<ProjectReference Include=\"{Path.Combine(repository, "src", projectName, projectName + ".csproj")}\" />",
                            StringComparison.Ordinal);
                    })
                    : content;
                await File.WriteAllTextAsync(destination, actual, Ct);
            }

            var lambda = await File.ReadAllTextAsync(Path.Combine(api, "EntryPointLambda.cs"), Ct);
            lambda.Should().Contain("AwsWebAppMultiTriggerEntryPointBase<OrdersStartup>")
                .And.Contain("protected override void ConfigureWebHostBuilder(IWebHostBuilder builder)")
                .And.Contain("TestHook.Configure(builder);")
                .And.Contain("protected override void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder)")
                .And.Contain("::RestApiHandlerAsync").And.Contain("::HttpApiV2HandlerAsync").And.Contain("::AlbHandlerAsync");
            lambda.Split("AddAwsSystemsManagerParameterStore(", StringSplitOptions.None).Length.Should().Be(2);

            await File.WriteAllTextAsync(Path.Combine(api, "TestHook.cs"), """
                namespace App.Orders;

                public static class TestHook
                {
                    public static int Calls { get; private set; }
                    public static void Configure(IWebHostBuilder builder) => Calls++;
                    public static void Configure(WebApplicationBuilder builder) { }
                }
                """, Ct);
            await File.WriteAllTextAsync(Path.Combine(runner, "Runner.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Exe</OutputType>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <Nullable>enable</Nullable>
                  </PropertyGroup>
                  <ItemGroup>
                    <ProjectReference Include="{Path.Combine(api, "Orders.csproj")}" />
                    <ProjectReference Include="{Path.Combine(repository, "src", "Testing.Runtime.Web.Aws", "Testing.Runtime.Web.Aws.csproj")}" />
                  </ItemGroup>
                </Project>
                """, Ct);
            await File.WriteAllTextAsync(Path.Combine(runner, "Program.cs"), """
                using Amazon.Lambda.TestUtilities;
                using Anarchy.Toolkit.Testing.Runtime.Web.Aws;
                using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.Anarchy.Toolkit.Runtime.Web.Aws;
                using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.System.Net.Http;
                using App.Orders;

                var entryPoint = new EntryPointLambda();
                using var request = new HttpRequestMessage(HttpMethod.Get, "/health/instance");
                var eventV2 = await request.ToApiGatewayHttpApiV2ProxyRequestAsync();
                var v2 = await entryPoint.HttpApiV2HandlerAsync(eventV2, new TestLambdaContext());
                if (v2 is null || v2.StatusCode != 200 || v2.Body is null || !v2.Body.Contains("healthy", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"HTTP API v2: {v2?.StatusCode} {v2?.Body}");

                foreach (var trigger in new[] { LambdaTrigger.RestApi, LambdaTrigger.ApplicationLoadBalancer })
                {
                    using var triggerRequest = new HttpRequestMessage(HttpMethod.Get, "/health/instance");
                    var response = await entryPoint.InvokeAsync(triggerRequest, trigger);
                    if (response.StatusCode != 200 || response.Body is null || !response.Body.Contains("healthy", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"{trigger}: {response.StatusCode} {response.Body}");
                }
                if (entryPoint.HostsBuilt != 3 || TestHook.Calls != 3)
                    throw new InvalidOperationException($"Expected one host and preset hook per trigger: {entryPoint.HostsBuilt} hosts, {TestHook.Calls} hooks.");
                """, Ct);

            await RunAsync(runner, "build", "Runner.csproj", "-c", "Release", "-p:TreatWarningsAsErrors=true");
            await RunAsync(runner, "run", "--project", "Runner.csproj", "-c", "Release", "--no-build");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static async Task RunAsync(string directory, params string[] arguments)
    {
        using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(TestContext.Current.CancellationToken);
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["AuthService__Host"] = "https://auth.example.local/";
        start.Environment["AuthService__ClientId"] = "orders-api";
        start.Environment["AuthService__ClientSecretName"] = "orders-api-client-secret";
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet.");
        var output = process.StandardOutput.ReadToEndAsync(Ct);
        var errors = process.StandardError.ReadToEndAsync(Ct);
        await process.WaitForExitAsync(Ct);
        process.ExitCode.Should().Be(0, $"dotnet {string.Join(' ', arguments)}: {await output}\n{await errors}");
    }

    private static string PhysicalPath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var root = Path.GetPathRoot(fullPath)!;
        var current = root;
        foreach (var part in Path.GetRelativePath(root, fullPath).Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            current = new DirectoryInfo(current).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? current;
        }
        return current;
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
}
