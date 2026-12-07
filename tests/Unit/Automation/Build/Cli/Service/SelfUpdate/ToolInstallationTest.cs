using Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Service.SelfUpdate;

public class ToolInstallationTest
{
    private const string Store = ".store/anarchy.toolkit.automation.build.cli/2.0.0/anarchy.toolkit.automation.build.cli/2.0.0/tools/net10.0/any/";

    [Fact]
    public void Detect_GlobalTool()
    {
        var installation = ToolInstallation.Detect("/home/me/.dotnet/tools/" + Store, null, "/home/me", isWindows: false);

        installation.Kind.Should().Be(ToolInstallationKind.Global);
        installation.UpdateCommand("2.1.0").Should()
            .Be("dotnet tool update --global Anarchy.Toolkit.Automation.Build.Cli --version 2.1.0");
        var rerun = installation.RerunCommand(["new"]);
        rerun.FileName.Should().Be("/home/me/.dotnet/tools" + Path.DirectorySeparatorChar + "anarchy-toolkit");
        rerun.Arguments.Should().Equal("new");
        installation.CanUpdateInPlace.Should().BeTrue();
    }

    [Fact]
    public void Detect_ToolPath()
    {
        var installation = ToolInstallation.Detect("/opt/tools/" + Store, null, "/home/me", isWindows: false);

        installation.Kind.Should().Be(ToolInstallationKind.ToolPath);
        installation.UpdateArguments("2.1.0").Should()
            .Equal("tool", "update", "--tool-path", "/opt/tools", "Anarchy.Toolkit.Automation.Build.Cli", "--version", "2.1.0");
    }

    [Fact]
    public void Detect_WindowsGlobalToolCannotUpdateInPlace()
    {
        var installation = ToolInstallation.Detect(
            @"C:\Users\Me\.dotnet\tools\" + Store.Replace('/', '\\'), null, @"c:\users\me", isWindows: true);

        installation.Kind.Should().Be(ToolInstallationKind.Global);
        installation.RerunCommand([]).FileName.Should().EndWith("anarchy-toolkit.exe");
        installation.CanUpdateInPlace.Should().BeFalse();
    }

    [Fact]
    public void Detect_LocalToolFromTheGlobalPackagesFolder()
    {
        var installation = ToolInstallation.Detect(
            "/home/me/.nuget/packages/anarchy.toolkit.automation.build.cli/2.0.0/tools/net10.0/any/",
            "/home/me/.nuget/packages/", "/home/me", isWindows: true);

        installation.Kind.Should().Be(ToolInstallationKind.Local);
        installation.CanUpdateInPlace.Should().BeTrue();
        installation.UpdateCommand("2.1.0").Should()
            .Be("dotnet tool update Anarchy.Toolkit.Automation.Build.Cli --version 2.1.0");
        installation.RerunCommand(["new", "api"]).Arguments.Should().Equal("tool", "run", "anarchy-toolkit", "--", "new", "api");
    }

    [Fact]
    public void Detect_SourceBuildIsUnknown()
    {
        ToolInstallation.Detect("/repo/src/Automation.Build.Cli/bin/Debug/net10.0/", "/home/me/.nuget/packages", "/home/me", false)
            .Kind.Should().Be(ToolInstallationKind.Unknown);
    }
}
