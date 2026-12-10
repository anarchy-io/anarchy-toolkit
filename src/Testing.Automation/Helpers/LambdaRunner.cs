using System.Text.Json;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Testing.Automation.Helpers;

/// <summary>
/// A console project that invokes a generated Lambda API's <c>EntryPointLambda</c> in process, through
/// <c>Anarchy.Toolkit.Testing.Runtime.Web.Aws</c>, and prints the health body.
/// </summary>
public static partial class LambdaRunner
{
    /// <summary>
    /// The default reference to the Lambda test kit. The runner lives in the solution folder and inherits its central
    /// package management, so the version comes from the solution's <c>Directory.Packages.props</c>.
    /// </summary>
    public const string DefaultTestKitReference = """<PackageReference Include="Anarchy.Toolkit.Testing.Runtime.Web.Aws" />""";

    /// <summary>
    /// Writes <c>Runner.csproj</c> and <c>Program.cs</c> into <paramref name="directory"/> for the Lambda API
    /// <paramref name="lambdaProject"/> and returns the runner project path.
    /// </summary>
    /// <param name="directory">The runner folder, created if missing.</param>
    /// <param name="lambdaProject">The generated Lambda API project.</param>
    /// <param name="testKitReference">The MSBuild item referencing the Lambda test kit (a package or project reference).</param>
    /// <param name="path">The health path to request.</param>
    /// <param name="cancellationToken">Cancels the writes.</param>
    public static async Task<string> WriteAsync(string directory, string lambdaProject, string testKitReference = DefaultTestKitReference,
        string path = HealthProbe.InstancePath, CancellationToken cancellationToken = default)
    {
        var @namespace = await FindNamespaceAsync(Path.GetDirectoryName(lambdaProject)!, cancellationToken);
        Directory.CreateDirectory(directory);
        var runner = Path.Combine(directory, "Runner.csproj");
        await File.WriteAllTextAsync(runner, Project(lambdaProject, testKitReference), cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory, "Program.cs"), Program(@namespace, path), cancellationToken);
        return runner;
    }

    /// <summary>Runs the built runner (Release, no build) and returns the body it printed, for <paramref name="path"/> when given.</summary>
    /// <exception cref="PresetVerificationException">The runner failed or the Lambda answered another status.</exception>
    public static async Task<JsonElement> InvokeAsync(string runner, IReadOnlyDictionary<string, string> environment,
        string? path = null, CancellationToken cancellationToken = default)
    {
        var output = await ProcessRunner.RunAsync(Path.GetDirectoryName(runner)!, "dotnet",
            ["run", "--project", Path.GetFileName(runner), "-c", "Release", "--no-build", .. path is null ? Array.Empty<string>() : ["--", path]],
            environment, cancellationToken);
        var body = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[^1];
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    internal static string Project(string lambdaProject, string testKitReference) => $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <OutputType>Exe</OutputType>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <GenerateDocumentationFile>false</GenerateDocumentationFile>
            <WarningsNotAsErrors>$(WarningsNotAsErrors);NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>
          </PropertyGroup>
          <ItemGroup>
            <ProjectReference Include="{lambdaProject}" />
            {testKitReference}
          </ItemGroup>
        </Project>
        """;

    internal static string Program(string @namespace, string path) => $$"""
        using Anarchy.Toolkit.Testing.Runtime.Web.Aws;
        using Anarchy.Toolkit.Testing.Runtime.Web.Aws.Extensions.Anarchy.Toolkit.Runtime.Web.Aws;
        using {{@namespace}};

        using var request = new HttpRequestMessage(HttpMethod.Get, args.Length > 0 ? args[0] : "{{path}}");
        var response = await new EntryPointLambda().InvokeAsync(request, LambdaTrigger.RestApi);
        if (response.StatusCode != 200)
            throw new InvalidOperationException($"{response.StatusCode} {response.Body}");
        Console.WriteLine(response.Body);
        """;

    private static async Task<string> FindNamespaceAsync(string projectDirectory, CancellationToken cancellationToken)
    {
        foreach (var file in Directory.EnumerateFiles(projectDirectory, "*.cs", SearchOption.AllDirectories))
        {
            var text = await File.ReadAllTextAsync(file, cancellationToken);
            if (text.Contains("class EntryPointLambda", StringComparison.Ordinal))
            {
                var match = NamespaceRegex().Match(text);
                if (match.Success)
                {
                    return match.Groups[1].Value;
                }
            }
        }

        throw new PresetVerificationException($"No EntryPointLambda was found under {projectDirectory}.");
    }

    [GeneratedRegex("namespace\\s+([\\w.]+)", RegexOptions.None, 1000)]
    private static partial Regex NamespaceRegex();
}
