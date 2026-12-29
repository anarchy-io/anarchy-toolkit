using Anarchy.Toolkit.Automation.Build.Cli.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Service;
using System.Text.Json;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service;

/// <summary>The test framework a project gets from the solution's shared props and targets, as MSBuild evaluates them.</summary>
/// <param name="IsPresent">Whether the project gets a test framework, so that adding another would duplicate or contradict it.</param>
/// <param name="IsTestingPlatform">Whether that framework runs on Microsoft.Testing.Platform.</param>
internal sealed record InheritedTestFramework(bool IsPresent, bool IsTestingPlatform)
{
    // Each makes the framework's packages run the project on Microsoft.Testing.Platform.
    private static readonly string[] TestingPlatformProperties = ["EnableMSTestRunner", "EnableNUnitRunner", "IsTestingPlatformApplication"];

    /// <summary>Evaluates the project, which references no test framework itself; it needs no restore.</summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="project">The project file.</param>
    /// <returns>What the project inherits.</returns>
    /// <exception cref="TestProjectEvaluationException">Thrown when MSBuild cannot evaluate the project.</exception>
    public static InheritedTestFramework Evaluate(string root, string project)
    {
        var (exitCode, output, error) = LocalProcessTasks.Run(root, "dotnet",
            ["msbuild", project, "-nologo", "-getItem:PackageReference", $"-getProperty:{string.Join(',', TestingPlatformProperties)}"]);
        if (exitCode != 0)
        {
            throw new TestProjectEvaluationException(project, output + error);
        }

        using var evaluation = JsonDocument.Parse(output);
        var packages = evaluation.RootElement.GetProperty("Items").GetProperty("PackageReference").EnumerateArray()
            .Select(item => item.GetProperty("Identity").GetString()!).ToArray();
        var xunitV3 = packages.Contains(DependencyInjectionTestProject.XunitPackage, StringComparer.OrdinalIgnoreCase);
        var other = packages.Any(id => id.Equals("xunit", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("NUnit", StringComparison.OrdinalIgnoreCase) || id.StartsWith("MSTest", StringComparison.OrdinalIgnoreCase));
        var properties = evaluation.RootElement.GetProperty("Properties");

        return new InheritedTestFramework(xunitV3 || other, xunitV3 || (other && TestingPlatformProperties.Any(name =>
            string.Equals(properties.GetProperty(name).GetString(), "true", StringComparison.OrdinalIgnoreCase))));
    }
}
