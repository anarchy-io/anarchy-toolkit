using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public sealed class DirectoryBuildPropsTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneratedProps_KeepNuGetAdvisoriesAsWarnings_WithAndWithoutTheTreatWarningsAsErrorsFlag(bool passFlag)
    {
        var root = Directory.CreateTempSubdirectory("anarchy-props-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "Directory.Build.props"), TemplateFiles.Render("Solution/Directory.Build.props"), TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "Directory.Build.local.props"),
                "<Project><PropertyGroup><LocalPropsApplied>yes</LocalPropsApplied></PropertyGroup></Project>", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "P.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />", TestContext.Current.CancellationToken);
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "msbuild", "P.csproj", "-getProperty:WarningsNotAsErrors,TreatWarningsAsErrors,NuGetAudit,LocalPropsApplied" })
            {
                start.ArgumentList.Add(argument);
            }

            if (passFlag)
            {
                start.ArgumentList.Add("-p:TreatWarningsAsErrors=true");
            }

            using var process = Process.Start(start)!;
            var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);

            process.ExitCode.Should().Be(0, output);
            output.Should().Contain("NU1901;NU1902;NU1903;NU1904").And.Contain("\"TreatWarningsAsErrors\": \"true\"")
                .And.Contain("\"LocalPropsApplied\": \"yes\"").And.NotContain("\"NuGetAudit\": \"false\"");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
