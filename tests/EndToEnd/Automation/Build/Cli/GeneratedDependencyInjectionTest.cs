using Anarchy.Toolkit.Automation.Build.Cli.Service;
using AwesomeAssertions;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

/// <summary>Exercises generated web DI tests against the checked-out toolkit.</summary>
public partial class GeneratedDependencyInjectionTest
{
    // The suite is scaffolded after the applications, the order that adds every DI test at once; which suites get them
    // in each order is unit tested, so this only proves the generated tests compile and pass.
    [Fact]
    public async Task Scaffold_TestSuiteAfterWebApplications_GeneratedTestsCompileAndRun()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-scaffold-").FullName;
        try
        {
            var prompter = new ScriptedPrompter();
            var tool = new ToolApplication(prompter, Fixture.ToolkitSolutionFixture.Versions, root);
            tool.Run(["bootstrap", "Shop", "--output", root, "--no-tests"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            foreach (var (kind, name) in new[] { ("api", "Orders"), ("ui", "Admin"), ("job", "Worker") })
            {
                tool.Run(["scaffold", kind, name], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            }

            tool.Run(["scaffold", "tests", "integration"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));

            AssertGeneratedTests(root, "Integration");
            await RunGeneratedTestsAsync(root, "Integration");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void AssertGeneratedTests(string root, string kind)
    {
        var directory = Path.Combine(root, "tests", kind);
        File.Exists(Path.Combine(directory, "Orders", "EntryPointDependencyInjectionTest.cs")).Should().BeTrue();
        File.Exists(Path.Combine(directory, "Admin", "EntryPointDependencyInjectionTest.cs")).Should().BeTrue();
        Directory.Exists(Path.Combine(directory, "Worker")).Should().BeFalse();
    }

    private static async Task RunGeneratedTestsAsync(string root, params string[] kinds)
    {
        var repository = FindRepository();
        foreach (var project in Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
                     .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}build{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            var content = await File.ReadAllTextAsync(project, TestContext.Current.CancellationToken);
            content = PackageReferenceRegex().Replace(content,
                match => $"<ProjectReference Include=\"{Path.Combine(repository, "src", match.Groups[1].Value, match.Groups[1].Value + ".csproj")}\" />");
            await File.WriteAllTextAsync(project, content, TestContext.Current.CancellationToken);
        }

        foreach (var kind in kinds)
        {
            var output = await RunAsync(root, "run", "--project", $"tests/{kind}/{kind}.csproj", "-c", "Release", "-p:TreatWarningsAsErrors=true", "--",
                "-class", "*EntryPointDependencyInjectionTest");
            output.Should().MatchRegex("(?i)(total(?: tests)?|passed|succeeded)\\s*[:=]\\s*2\\b", $"both generated {kind} tests must actually run");
        }
    }

    private static async Task<string> RunAsync(string root, params string[] arguments)
    {
        using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(TestContext.Current.CancellationToken);
        var process = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            process.ArgumentList.Add(argument);
        }

        using var run = Process.Start(process) ?? throw new InvalidOperationException("Could not start dotnet.");
        var stdout = run.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var stderr = run.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await run.WaitForExitAsync(TestContext.Current.CancellationToken);
        var output = await stdout;
        run.ExitCode.Should().Be(0, $"dotnet {string.Join(' ', arguments)} should succeed: {output}\n{await stderr}");
        return output;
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

    [GeneratedRegex("<PackageReference Include=\"Anarchy\\.Toolkit\\.([^\"]+)\"(?: Version=\"[^\"]+\")? />", RegexOptions.None, 1000)]
    private static partial Regex PackageReferenceRegex();
}
