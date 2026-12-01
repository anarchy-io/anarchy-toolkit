using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public class PresetRenderingTest
{
    private static readonly ScaffoldExtras Extras = new() {
        Modules = new PresetCode { Usings = ["Acme.Telemetry"], Lines = ["new ModuleAcmeTelemetry()"] },
        HostBuilderHooks = new PresetCode { Usings = ["Acme.Hosting"], Lines = ["AcmeEnvironments.Configure()"] },
        ParameterStorePaths = ["/acme/${env:STAGE}/orders"]
    };

    [Theory]
    [InlineData(ApplicationKind.Api)]
    [InlineData(ApplicationKind.Ui)]
    [InlineData(ApplicationKind.Job)]
    public void Startup_AppliesPresetModulesBeforeTheToolkitModules(ApplicationKind kind)
    {
        var files = Render(new ApplicationSpec(kind, "Orders"), Extras);

        var startup = files[StartupFile(files)];
        startup.Should().Contain("using Acme.Telemetry;");
        startup.IndexOf(".UseModule(new ModuleAcmeTelemetry(), Configuration, Environment)", StringComparison.Ordinal)
            .Should().BePositive().And.BeLessThan(startup.IndexOf(".UseModule(new ModuleLibConfiguration<", StringComparison.Ordinal));
    }

    [Fact]
    public void Startup_WithModulesInTheLibrary_AppliesTheLibraryComposition()
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Api, "Orders"),
            Extras with { ModulesInLibrary = true, LibraryCompositionNamespace = "Acme.Orders.Library.Bootstrap.DependencyInjection" });

        files[StartupFile(files)].Should().Contain(".UseModule<ModuleLibraryComposition>(Configuration, Environment)")
            .And.Contain("using Acme.Orders.Library.Bootstrap.DependencyInjection;").And.NotContain("ModuleAcmeTelemetry");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JobStartup_RegistersTheHeartbeatWhenEnabled(bool heartbeat)
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Job, "Orders") { Heartbeat = heartbeat }, ScaffoldExtras.None);

        files[StartupFile(files)].Contains(".AddHeartbeat()", StringComparison.Ordinal).Should().Be(heartbeat);
        files["Orders.csproj"].Contains(ApplicationSpec.WorkersPackageId, StringComparison.Ordinal).Should().Be(heartbeat);
    }

    [Fact]
    public void Defaults_KeepTodaysEntryPoints()
    {
        var api = Render(new ApplicationSpec(ApplicationKind.Api, "Orders") { Container = true }, ScaffoldExtras.None);

        api["EntryPointLocal.cs"].Should().Contain("WebAppEntryPoint.RunWebHost<Startup>(args, 5000, 5001);");
        api["EntryPointContainer.cs"].Should().Contain("WebAppEntryPoint.RunContainerWebHost<Startup>(args);");
    }

    [Fact]
    public void WebEntryPoints_RunTheHooksAndOneParameterStoreSourceBeforeTheEnvironmentVariables()
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Api, "Orders") { Container = true, ApiLambda = true }, Extras);

        files["EntryPointLocal.cs"].Should().Contain("new WebHostOptions { PortInsecure = 5000, PortSecure = 5001 }, builder =>")
            .And.Contain("AcmeEnvironments.Configure();").And.Contain("using Acme.Hosting;");
        files["EntryPointContainer.cs"].Should().Contain("RunContainerWebHost<Startup>(args, builder =>")
            .And.Contain("(configuration, environment) => configuration.AddAwsSystemsManagerParameterStore(environment, [\"/acme/${env:STAGE}/orders\"]");
        var lambda = files["EntryPointLambda.cs"];
        lambda.Should().Contain("protected override void ConfigureWebHostBuilder(IWebHostBuilder builder)")
            .And.Contain("protected override void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder)");
        Count(lambda, "AddAwsSystemsManagerParameterStore(").Should().Be(1);
    }

    [Fact]
    public void ContainerJob_ServesHealthInProcessWithoutSystemdOnThePortFromTheEnvironment()
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Job, "Orders") { Container = true }, Extras);

        var entryPoint = files["EntryPointLocal.cs"];
        entryPoint.Should().Contain("base(new AppHostOptions { UseSystemd = false })")
            .And.Contain("builder.UseInProcessApplicationHealth(typeof(EntryPointWorker).Assembly, ContainerPort());")
            .And.Contain("Environment.GetEnvironmentVariable(\"PORT\")")
            .And.Contain("AcmeEnvironments.Configure();");
        files["Orders.csproj"].Should().Contain(ApplicationSpec.WorkersPackageId);
    }

    private static IReadOnlyDictionary<string, string> Render(ApplicationSpec app, ScaffoldExtras extras) =>
        ApplicationTemplates.Render(new ApplicationContext(app, "Orders", "Orders", null, (5000, 5001), null) {
            Extras = extras,
            ExtraPackages = app.PackageIds.Skip(1).Select(id => (id, (string?)null)).ToArray()
        });

    private static string StartupFile(IReadOnlyDictionary<string, string> files) =>
        files.Keys.Single(key => key.StartsWith("Composition/", StringComparison.Ordinal) && key.EndsWith("Startup.cs", StringComparison.Ordinal));

    private static int Count(string text, string value) => text.Split(value).Length - 1;
}
