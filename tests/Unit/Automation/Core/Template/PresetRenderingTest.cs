using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public class PresetRenderingTest
{
    private static readonly ScaffoldExtras Extras = new()
    {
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
            .Should().BePositive().And.BeLessThan(startup.IndexOf(".UseModule(new ModuleLibBootstrap<", StringComparison.Ordinal));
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
    public void JobStartup_RegistersHeartbeatWhenEnabledAndAlwaysReferencesWorkersForWorkerJobs(bool heartbeat)
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Job, "Orders") { Heartbeat = heartbeat }, ScaffoldExtras.None);

        files[StartupFile(files)].Contains(".AddHeartbeat()", StringComparison.Ordinal).Should().Be(heartbeat);
        files["Orders.csproj"].Contains(ApplicationSpec.WorkersPackageId, StringComparison.Ordinal).Should().BeTrue();
    }

    [Fact]
    public void Defaults_KeepTodaysEntryPoints()
    {
        var api = Render(new ApplicationSpec(ApplicationKind.Api, "Orders") { Container = true }, ScaffoldExtras.None);

        api["EntryPoint.cs"].Should().Contain("WebAppEntryPoint.Run<Startup>(args, 5000, 5001);");
    }

    [Fact]
    public void WebEntryPoints_RunTheHooksAndOneParameterStoreSourceBeforeTheEnvironmentVariables()
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Api, "Orders") { Container = true, ApiLambda = true }, Extras);

        var entryPoint = files["EntryPoint.cs"];
        entryPoint.Should().Contain("new WebHostOptions { PortInsecure = 5000, PortSecure = 5001 }")
            .And.Contain("configureLocalWebHostBuilder: builder =>").And.Contain("configureContainerWebApplicationBuilder: builder =>")
            .And.Contain("AcmeEnvironments.Configure();").And.Contain("using Acme.Hosting;")
            .And.Contain("configuration.AddAwsSystemsManagerParameterStore(environment, [\"/acme/${env:STAGE}/orders\"]");
        Count(entryPoint, "AddAwsSystemsManagerParameterStore(").Should().Be(1);
        var lambda = files["EntryPointLambda.cs"];
        lambda.Should().Contain("protected override void ConfigureWebHostBuilder(IWebHostBuilder builder)")
            .And.Contain("protected override void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder)");
        Count(lambda, "AddAwsSystemsManagerParameterStore(").Should().Be(1);
    }

    [Fact]
    public void WebEntryPoints_WithResponseStreaming_InheritsThePresetHooksAndConfiguration()
    {
        var app = new ApplicationSpec(ApplicationKind.Api, "Orders") { ApiLambda = true };
        var buffered = Render(app, Extras);
        var streaming = Render(app with { ResponseStreaming = true }, Extras);

        streaming["EntryPointLambda.cs"].Should().Be(buffered["EntryPointLambda.cs"]
            .Replace("public sealed class EntryPointLambda", "public class EntryPointLambda", StringComparison.Ordinal))
            .And.Contain("AcmeEnvironments.Configure();").And.Contain("/acme/${env:STAGE}/orders");
        streaming["EntryPointLambdaStreaming.cs"].Should().Contain("public sealed class EntryPointLambdaStreaming : EntryPointLambda")
            .And.Contain("protected override bool ResponseStreaming => true;")
            .And.Contain("Orders::Orders.EntryPointLambdaStreaming::HttpApiV2HandlerAsync")
            .And.NotContain("AcmeEnvironments").And.NotContain("AddAwsSystemsManagerParameterStore");
    }

    [Fact]
    public void ContainerJob_ServesHealthInProcessWithoutSystemdOnThePortFromTheEnvironment()
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Job, "Orders") { Container = true }, Extras);

        var entryPoint = files["EntryPoint.cs"];
        entryPoint.Should().Contain("base(new AppHostOptions { UseSystemd = false })")
            .And.Contain("builder.UseInProcessApplicationHealth(typeof(EntryPointWorker).Assembly, ContainerPort());")
            .And.Contain("Environment.GetEnvironmentVariable(\"PORT\")")
            .And.Contain("AcmeEnvironments.Configure();");
        files["Orders.csproj"].Should().Contain(ApplicationSpec.WorkersPackageId);
    }

    private static IReadOnlyDictionary<string, string> Render(ApplicationSpec app, ScaffoldExtras extras) =>
        ApplicationTemplates.Render(new ApplicationContext(app, "Orders", "Orders", null, (5000, 5001), null)
        {
            Extras = extras,
            ExtraPackages = app.PackageIds.Skip(1).Select(id => (id, (string?)null)).ToArray()
        });

    private static string StartupFile(IReadOnlyDictionary<string, string> files) =>
        files.Keys.Single(key => key.StartsWith("Composition/", StringComparison.Ordinal) && key.EndsWith("Startup.cs", StringComparison.Ordinal));

    private static int Count(string text, string value) => text.Split(value).Length - 1;
}
