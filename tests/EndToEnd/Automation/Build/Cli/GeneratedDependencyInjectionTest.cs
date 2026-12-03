using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

/// <summary>Exercises generated web DI tests against the checked-out toolkit.</summary>
public class GeneratedDependencyInjectionTest
{
    [Theory]
    [InlineData("EndToEnd", false)]
    public async Task Bootstrap_WebApplications_GeneratedTestsCompileAndRun(string kind, bool sharedSettings)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-bootstrap-").FullName;
        try
        {
            var applications = new[] {
                new ApplicationSpec(ApplicationKind.Api, "Orders"),
                new ApplicationSpec(ApplicationKind.Ui, "Admin"),
                new ApplicationSpec(ApplicationKind.Job, "Worker")
            };
            var plan = new SolutionPlan("Shop", root, SolutionLayout.Default, applications) {
                TestKinds = [kind],
                SharedAppSettings = sharedSettings
            };
            SolutionBootstrapper.Create(plan, Fixture.ToolkitSolutionFixture.Versions);
            AssertGeneratedTests(root, kind);
            await RunGeneratedTestsAsync(root, kind);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Scaffold_WebApplicationsAndTestSuite_GeneratedTestsCompileAndRun(bool testsFirst)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-di-scaffold-").FullName;
        try
        {
            var prompter = new ScriptedPrompter();
            var tool = new ToolApplication(prompter, Fixture.ToolkitSolutionFixture.Versions, root);
            var bootstrap = testsFirst
                ? new[] { "bootstrap", "Shop", "--output", root }
                : new[] { "bootstrap", "Shop", "--output", root, "--no-tests" };
            tool.Run(bootstrap, interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            foreach (var (kind, name) in new[] { ("api", "Orders"), ("ui", "Admin"), ("job", "Worker") })
                tool.Run(["scaffold", kind, name], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            if (!testsFirst)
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

    private static async Task RunGeneratedTestsAsync(string root, string kind)
    {
        var repository = FindRepository();
        foreach (var project in Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
                     .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}build{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            var content = await File.ReadAllTextAsync(project, TestContext.Current.CancellationToken);
            content = Regex.Replace(content, "<PackageReference Include=\"Anarchy\\.Toolkit\\.([^\"]+)\"(?: Version=\"[^\"]+\")? />",
                match => $"<ProjectReference Include=\"{Path.Combine(repository, "src", match.Groups[1].Value, match.Groups[1].Value + ".csproj")}\" />");
            await File.WriteAllTextAsync(project, content, TestContext.Current.CancellationToken);
        }

        var process = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "run", "--project", $"tests/{kind}/{kind}.csproj", "-c", "Release", "-p:TreatWarningsAsErrors=true", "--", "-class", "*EntryPointDependencyInjectionTest" })
            process.ArgumentList.Add(argument);
        using var run = Process.Start(process) ?? throw new InvalidOperationException("Could not start generated tests.");
        var stdout = run.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var stderr = run.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await run.WaitForExitAsync(TestContext.Current.CancellationToken);
        var output = await stdout;
        run.ExitCode.Should().Be(0, $"the generated tests should run: {output}\n{await stderr}");
        output.Should().MatchRegex("(?i)(total(?: tests)?|passed|succeeded)\\s*[:=]\\s*2\\b", "both generated tests must actually run");
    }

    private static string FindRepository()
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Anarchy.Toolkit.sln"))) return directory.FullName;
        throw new InvalidOperationException("The toolkit solution was not found.");
    }
}
