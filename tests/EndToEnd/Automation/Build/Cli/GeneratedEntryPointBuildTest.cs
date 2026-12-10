using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.EndToEnd.Automation.Build.Cli;

/// <summary>Compiles real generated applications against the checked-out toolkit, without a published package feed.</summary>
public sealed partial class GeneratedEntryPointBuildTest
{
    [Fact]
    public async Task Bootstrap_BuildHostCompilesAndRootPropsAreVisibleFromNestedProjects()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-build-host-").FullName;
        // macOS links /var to /private/var; MSBuild must use one spelling for transitive project references.
        if (root.StartsWith("/var/", StringComparison.Ordinal))
        {
            root = "/private" + root;
        }

        try
        {
            var application = new ToolApplication(new ScriptedPrompter(), Fixture.ToolkitSolutionFixture.Versions, root);
            application.Run(["bootstrap", "Anarchy.Echoes", "--output", root, "--no-tests"], interactive: false).Should().Be(0);

            var project = Path.Combine(root, "build", "_build.csproj");
            var content = await File.ReadAllTextAsync(project, TestContext.Current.CancellationToken);
            content = content.Replace("<PackageReference Include=\"Anarchy.Toolkit.Automation.Build\" />",
                $"<ProjectReference Include=\"{Path.Combine(FindRepository(), "src", "Automation.Build", "Automation.Build.csproj")}\" />",
                StringComparison.Ordinal);
            await File.WriteAllTextAsync(project, content, TestContext.Current.CancellationToken);

            var props = await File.ReadAllTextAsync(Path.Combine(root, "Directory.Build.props"), TestContext.Current.CancellationToken);
            props.Should().Contain("<LangVersion>14.0</LangVersion>").And.Contain("<GenerateDocumentationFile>true</GenerateDocumentationFile>")
                .And.Contain("$(MSBuildThisFileDirectory)Directory.Packages.props").And.Contain("Pack=\"false\"");

            // The generated libraries reference unpublished toolkit versions: build them against the checked-out sources.
            foreach (var library in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories))
            {
                var text = await File.ReadAllTextAsync(library, TestContext.Current.CancellationToken);
                text = PackageReferenceRegex().Replace(text, match =>
                    $"<ProjectReference Include=\"{Path.Combine(FindRepository(), "src", match.Groups[1].Value, match.Groups[1].Value + ".csproj")}\" />");
                await File.WriteAllTextAsync(library, text, TestContext.Current.CancellationToken);
            }

            using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(TestContext.Current.CancellationToken);
            // Solution builds exclude the build host: building the solution compiles its libraries but not build/.
            var solutionStart = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "build", "Anarchy.Echoes.sln", "-c", "Release", "-p:TreatWarningsAsErrors=true" })
            {
                solutionStart.ArgumentList.Add(argument);
            }

            using (var solutionBuild = Process.Start(solutionStart) ?? throw new InvalidOperationException("Could not start dotnet build."))
            {
                var solutionStdout = solutionBuild.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
                var solutionStderr = solutionBuild.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
                await solutionBuild.WaitForExitAsync(TestContext.Current.CancellationToken);
                solutionBuild.ExitCode.Should().Be(0, $"the generated solution must compile: {await solutionStdout}\n{await solutionStderr}");
            }
            Directory.Exists(Path.Combine(root, "src", "Library", "Core", "bin")).Should().BeTrue("the solution build compiles its libraries");
            Directory.Exists(Path.Combine(root, "build", "bin")).Should().BeFalse("solution builds exclude the build host");

            // Running the build host still compiles it, with warnings as errors, and starts it.
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "run", "--project", "build/_build.csproj", "-c", "Release", "--property:TreatWarningsAsErrors=true", "--", "--help" })
            {
                start.ArgumentList.Add(argument);
            }

            using var build = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet run.");
            var stdout = build.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var stderr = build.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await build.WaitForExitAsync(TestContext.Current.CancellationToken);
            build.ExitCode.Should().Be(0, $"the generated host must compile and run: {await stdout}\n{await stderr}");
            Directory.Exists(Path.Combine(root, "build", "bin")).Should().BeTrue();

            var query = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "msbuild", "src/Library/Core/Core.csproj", "-getItem:Content" })
            {
                query.ArgumentList.Add(argument);
            }

            using var msbuild = Process.Start(query) ?? throw new InvalidOperationException("Could not start dotnet msbuild.");
            var output = msbuild.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var errors = msbuild.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await msbuild.WaitForExitAsync(TestContext.Current.CancellationToken);
            msbuild.ExitCode.Should().Be(0, await errors);
            using var items = System.Text.Json.JsonDocument.Parse(await output);
            var central = items.RootElement.GetProperty("Items").GetProperty("Content").EnumerateArray()
                .Single(item => item.GetProperty("Link").GetString() == "Directory.Packages.props");
            var actualPath = central.GetProperty("FullPath").GetString()!;
            actualPath.Should().EndWith(Path.Combine(Path.GetFileName(root), "Directory.Packages.props"));
            (await File.ReadAllTextAsync(actualPath, TestContext.Current.CancellationToken)).Should().Be(
                await File.ReadAllTextAsync(Path.Combine(root, "Directory.Packages.props"), TestContext.Current.CancellationToken));
            central.GetProperty("Pack").GetString().Should().Be("false");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task GeneratedEntryPoints_CompileForEveryHostKind()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-entrypoints-").FullName;
        // macOS links /var to /private/var; MSBuild must use one spelling for transitive project references.
        if (root.StartsWith("/var/", StringComparison.Ordinal))
        {
            root = "/private" + root;
        }

        try
        {
            var repository = FindRepository();
            // A bootstrapped solution's Directory.Build.props keeps NuGet advisories warnings under TreatWarningsAsErrors.
            await File.WriteAllTextAsync(Path.Combine(root, "Directory.Build.props"), """
                <Project>
                  <PropertyGroup>
                    <WarningsNotAsErrors>$(WarningsNotAsErrors);NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>
                  </PropertyGroup>
                </Project>
                """, TestContext.Current.CancellationToken);
            var applications = new[] {
                new ApplicationSpec(ApplicationKind.Api, "Orders") { Container = true, ApiLambda = true },
                new ApplicationSpec(ApplicationKind.Api, "ContainerAws") { Container = true },
                new ApplicationSpec(ApplicationKind.Api, "Bare") { Swagger = false },
                new ApplicationSpec(ApplicationKind.Ui, "Admin") { Container = true },
                new ApplicationSpec(ApplicationKind.Job, "Once") { JobMode = JobExecutionMode.Once, EventLambda = true },
                new ApplicationSpec(ApplicationKind.Job, "Worker") { JobMode = JobExecutionMode.Worker, EventLambda = true },
                new ApplicationSpec(ApplicationKind.Job, "ContainerWorkerAws") { JobMode = JobExecutionMode.Worker, Container = true },
                new ApplicationSpec(ApplicationKind.Cli, "Tool")
            };
            var generatedApplications = new List<(ApplicationSpec App, bool UsesParameterStore)>();
            foreach (var app in applications)
            {
                var directory = Path.Combine(root, app.Name);
                (string Id, string? Version)[] extraPackages = [
                    .. app.PackageIds.Skip(1).Where(id => id != ApplicationSpec.SwaggerPackageId).Select(id => (id, (string?)null)),
                    .. app.Name is "ContainerAws" or "ContainerWorkerAws" ? [("Anarchy.Toolkit.Bootstrap.Aws", (string?)null)] : Array.Empty<(string, string?)>()
                ];
                var context = new ApplicationContext(app, app.Name, $"App.{app.Name}", null, (5000, 5001), null)
                {
                    LayeringMode = LayeringMode.Folder,
                    ExtraPackages = extraPackages
                };
                var files = ApplicationTemplates.Render(context);
                foreach (var (path, content) in files)
                {
                    var destination = Path.Combine(directory, path);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    var actual = path.EndsWith(".csproj", StringComparison.Ordinal)
                        ? app.PackageIds.Concat(context.ExtraPackages.Select(package => package.Id)).Distinct(StringComparer.Ordinal)
                            .Aggregate(content, (project, packageId) => project.Replace($"<PackageReference Include=\"{packageId}\" />",
                                $"<ProjectReference Include=\"{Path.Combine(repository, "src", PackageProject(packageId), PackageProject(packageId) + ".csproj")}\" />",
                                StringComparison.Ordinal))
                        : content;
                    await File.WriteAllTextAsync(destination, actual, TestContext.Current.CancellationToken);
                }

                var usesParameterStore = app.ApiLambda || app.EventLambda || extraPackages.Any(package =>
                    string.Equals(package.Id, "Anarchy.Toolkit.Bootstrap.Aws", StringComparison.OrdinalIgnoreCase));
                generatedApplications.Add((app, usesParameterStore));
            }

            var solution = new XDocument(new XElement("Solution", applications.Select(app =>
                new XElement("Project", new XAttribute("Path", $"{app.Name}/{app.Name}.csproj")))));
            await File.WriteAllTextAsync(Path.Combine(root, "EntryPoints.slnx"), solution.ToString(), TestContext.Current.CancellationToken);

            using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(TestContext.Current.CancellationToken);
            var process = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "build", "EntryPoints.slnx", "-c", "Release", "-p:TreatWarningsAsErrors=true" })
            {
                process.ArgumentList.Add(argument);
            }

            using var build = Process.Start(process) ?? throw new InvalidOperationException("Could not start dotnet build.");
            var stdout = build.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var stderr = build.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await build.WaitForExitAsync(TestContext.Current.CancellationToken);
            build.ExitCode.Should().Be(0, $"all generated entry points must compile: {await stdout}\n{await stderr}");

            foreach (var (app, usesParameterStore) in generatedApplications)
            {
                var directory = Path.Combine(root, app.Name);
                var output = Path.Combine(directory, "bin", "Release", "net10.0");
                File.Exists(Path.Combine(output, $"App.{app.Name}.dll")).Should().BeTrue($"{app.Kind} {app.Name} must produce an assembly");
                foreach (var entryPoint in Directory.EnumerateFiles(directory, "EntryPoint*.cs"))
                {
                    var generated = await File.ReadAllTextAsync(entryPoint, TestContext.Current.CancellationToken);
                    generated.Split("AddAwsSystemsManagerParameterStore", StringSplitOptions.None).Length
                        .Should().Be(usesParameterStore ? 2 : 1, $"{Path.GetFileName(entryPoint)} in {app.Name} should contain one SSM call only when it references Bootstrap.Aws");
                }

                if (app.Kind == ApplicationKind.Api)
                {
                    File.Exists(Path.Combine(output, "Swashbuckle.AspNetCore.SwaggerGen.dll"))
                        .Should().Be(app.Swagger, $"{app.Name} references Swashbuckle only with Swagger");
                }
            }

            // The CLI application also runs: its help lists the sample command and exits successfully.
            var help = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { Path.Combine(root, "Tool", "bin", "Release", "net10.0", "App.Tool.dll"), "--help" })
            {
                help.ArgumentList.Add(argument);
            }

            using var cli = Process.Start(help) ?? throw new InvalidOperationException("Could not start the generated CLI.");
            var cliStdout = cli.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var cliStderr = cli.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await cli.WaitForExitAsync(TestContext.Current.CancellationToken);
            cli.ExitCode.Should().Be(0, $"the generated CLI must show its help: {await cliStdout}\n{await cliStderr}");
            (await cliStdout + await cliStderr).Should().Contain("hello");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task SharedSettingsSolution_CompilesAndCopiesTheSettingsIntoApplicationsOnly()
    {
        var root = Directory.CreateTempSubdirectory("anarchy-shared-").FullName;
        try
        {
            var repository = FindRepository();
            var prompter = new ScriptedPrompter();
            var application = new ToolApplication(prompter, Fixture.ToolkitSolutionFixture.Versions, root);
            application.Run(["bootstrap", "MyApp", "--output", root, "--no-tests"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            foreach (var (kind, name) in new[] { ("api", "Orders"), ("job", "Reports"), ("ui", "Admin") })
            {
                application.Run(["scaffold", kind, name], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
            }

            // Compile against the checked-out toolkit: each toolkit package reference becomes a project reference.
            foreach (var project in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories))
            {
                var content = PackageReferenceRegex().Replace(
                    await File.ReadAllTextAsync(project, TestContext.Current.CancellationToken),
                    match => $"<ProjectReference Include=\"{Path.Combine(repository, "src", match.Groups[1].Value, match.Groups[1].Value + ".csproj")}\" />");
                await File.WriteAllTextAsync(project, content, TestContext.Current.CancellationToken);
            }

            var apps = new[] { "src/Apps/Apis/Orders/Orders.csproj", "src/Apps/Jobs/Reports/Reports.csproj", "src/Apps/Ui/Admin/Admin.csproj" };
            foreach (var app in apps)
            {
                using var repositoryBuild = await RepositoryBuildLock.AcquireAsync(TestContext.Current.CancellationToken);
                var process = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var argument in new[] { "build", app, "-c", "Release", "-p:TreatWarningsAsErrors=true" })
                {
                    process.ArgumentList.Add(argument);
                }

                using var build = Process.Start(process) ?? throw new InvalidOperationException("Could not start dotnet build.");
                var stdout = build.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
                var stderr = build.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
                await build.WaitForExitAsync(TestContext.Current.CancellationToken);
                build.ExitCode.Should().Be(0, $"{app} must compile: {await stdout}\n{await stderr}");

                var output = Path.Combine(root, Path.GetDirectoryName(app)!, "bin", "Release", "net10.0");
                File.Exists(Path.Combine(output, "appsettings.json")).Should().BeTrue(app);
                File.Exists(Path.Combine(output, "appsettings.Development.json")).Should().BeTrue(app);
            }

            foreach (var layer in new[] { "Core", "Infrastructure", "Bootstrap", "Runtime" })
            {
                var output = Path.Combine(root, "src", "Library", layer, "bin", "Release", "net10.0");
                Directory.Exists(output).Should().BeTrue(layer);
                Directory.EnumerateFiles(output, "appsettings*.json").Should().BeEmpty(layer);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string PackageProject(string packageId) => packageId["Anarchy.Toolkit.".Length..];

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

    [GeneratedRegex("<PackageReference Include=\"Anarchy\\.Toolkit\\.([^\"]+)\" />", RegexOptions.None, 1000)]
    private static partial Regex PackageReferenceRegex();
}
