using Anarchy.Toolkit.Testing.Automation;
using Anarchy.Toolkit.Testing.Automation.Helpers;
using AwesomeAssertions;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Automation.Helpers;

public sealed class FreePortsTest
{
    [Fact]
    public void ReplacePorts_ReplacesTheInsecureAndSecurePorts()
    {
        FreePorts.ReplacePorts("new LocalPorts(5000, PortSecure = 5001)", 6000, 6001).Should().Be("new LocalPorts(6000, PortSecure = 6001)");
    }

    [Fact]
    public void ReplacePorts_KeepsANewPortThatContainsTheOldSecurePort()
    {
        FreePorts.ReplacePorts("Run(args, 5000, 5001)", 50012, 6001).Should().Be("Run(args, 50012, 6001)");
    }

    [Fact]
    public void ReplacePorts_ChangesOnlyGeneratedOptionsAndCanMoveThemAgain()
    {
        static string EntryPoint(int http, int https) => $$""""
            // WebAppEntryPoint.Run<Startup>(args, 5000, 5001);
            var text = "Run(args, 5000, 5001)";
            var quoted = @"a ""new LocalPorts(5000, 5001)""";
            var unrelated = new WebHostOptions { PortInsecure = 5000, PortSecure = 5001 };
            WebAppEntryPoint.Run<Startup>(
                args,
                new WebHostOptions { PortInsecure = {{http}}, /* 5001 */ PortSecure= {{https}} },
                configureLocalWebHostBuilder: builder => { SetTimeout(5000, 5001); });
            """";

        var moved = FreePorts.ReplacePorts(EntryPoint(5000, 5001), 5001, 60001);

        moved.Should().Be(EntryPoint(5001, 60001));
        FreePorts.ReplacePorts(moved, 5001, 60001).Should().Be(moved);
        FreePorts.ReplacePorts(moved, 7000, 7001).Should().Be(EntryPoint(7000, 7001));
    }

    [Theory]
    [InlineData("WebAppEntryPoint.Run<Startup>(args, 5000, 5000); var timeout = 5000;", "WebAppEntryPoint.Run<Startup>(args, 6100, 6101); var timeout = 5000;")]
    [InlineData("WebAppEntryPoint.RunWebHost<CurrentStartup>(args ,5000 , 5001 )", "WebAppEntryPoint.RunWebHost<CurrentStartup>(args ,6100 , 6101 )")]
    [InlineData("new LocalPorts( 5000,5001 )", "new LocalPorts( 6100,6101 )")]
    [InlineData("/* Run(args, 5000, 5001) */ Run(args, 5000, 5001)", "/* Run(args, 5000, 5001) */ Run(args, 6100, 6101)")]
    public void ReplacePorts_PreservesOtherTokensAndSpacing(string original, string expected)
    {
        FreePorts.ReplacePorts(original, 6100, 6101).Should().Be(expected);
    }

    [Theory]
    [InlineData("Run(args, 5000, 5001); Run(args, 5002, 5003);")]
    [InlineData("Run(args, 5000, 5001); Run(args, options);")]
    [InlineData("Run(args, 5000, 5001 + 1)")]
    [InlineData("Other.Run(args, 5000, 5001)")]
    [InlineData("Other . Run(args, 5000, 5001)")]
    [InlineData("SetTimeout(5000, 5001)")]
    [InlineData("var text = \"\"\"Run(args, 5000, 5001)\"\"\";")]
    [InlineData("Run(args, new WebHostOptions { PortInsecure = 5000, PortSecure = GetPort(5001) })")]
    public void ReplacePorts_RejectsAmbiguousOrUnsupportedCode(string code)
    {
        var replace = () => FreePorts.ReplacePorts(code, 6100, 6101);

        replace.Should().Throw<PresetVerificationException>();
    }

    [Fact]
    public void ReplacePorts_FailsWithoutPorts()
    {
        var replace = () => FreePorts.ReplacePorts("no ports", 1, 2);

        replace.Should().Throw<PresetVerificationException>();
    }

    [Fact]
    public async Task Next_ConcurrentCallsReturnDistinctPorts()
    {
        var ports = await Task.WhenAll(Enumerable.Range(0, 64)
            .Select(_ => Task.Run(FreePorts.Next, TestContext.Current.CancellationToken)));

        ports.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void IsFree_IsFalseWhileAPortIsListenedOn()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        FreePorts.IsFree(((IPEndPoint)listener.LocalEndpoint).Port).Should().BeFalse();
    }

    [Fact]
    public async Task UseInEntryPointAsync_WritesTwoDifferentPortsAndReturnsTheInsecureOne()
    {
        var entryPoint = Path.Combine(Path.GetTempPath(), $"anarchy-entry-point-{Guid.NewGuid():N}.cs");
        await File.WriteAllTextAsync(entryPoint, "Run<Startup>(args, 5000, 5001)", TestContext.Current.CancellationToken);

        try
        {
            var port = await FreePorts.UseInEntryPointAsync(entryPoint, TestContext.Current.CancellationToken);
            var written = Regex.Match(await File.ReadAllTextAsync(entryPoint, TestContext.Current.CancellationToken),
                @"args, (\d+), (\d+)\)", RegexOptions.None, TimeSpan.FromSeconds(1));

            written.Groups[1].Value.Should().Be(port.ToString());
            written.Groups[2].Value.Should().NotBe(port.ToString()).And.NotBe("5001");
        }
        finally
        {
            File.Delete(entryPoint);
        }
    }

    [Fact]
    public void LambdaRunnerProject_ReferencesTheLambdaAndTheTestKitWithCentralVersions()
    {
        var project = LambdaRunner.Project("/s/Payments.csproj", LambdaRunner.DefaultTestKitReference);

        project.Should().Contain("<ProjectReference Include=\"/s/Payments.csproj\" />")
            .And.Contain(LambdaRunner.DefaultTestKitReference)
            .And.NotContain("ManagePackageVersionsCentrally");
        LambdaRunner.Program("Acme.Payments", "/health").Should().Contain("using Acme.Payments;").And.Contain("\"/health\"");
    }
}
