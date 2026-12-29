using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public class ApplicationTemplatesTest
{
    [Fact]
    public void RenderApi_UsesApplicationTelemetryInThePingController()
    {
        var context = new ApplicationContext(new ApplicationSpec(ApplicationKind.Api, "Orders"), "Orders.Api", "Orders.Api",
            null, (5000, 5001), null);

        var files = ApplicationTemplates.Render(context);

        files["Presentation/Controller/PingController.cs"]
            .Should().Contain("AppTelemetry telemetry").And.Contain("telemetry.LogInformation(this.CalledFrom()")
            .And.NotContain("Observer");
    }

    [Theory]
    [InlineData(ApplicationKind.Api, "OrdersStartup")]
    [InlineData(ApplicationKind.Ui, "OrdersStartup")]
    [InlineData(ApplicationKind.Job, "OrdersStartup")]
    [InlineData(ApplicationKind.Cli, "OrdersStartup")]
    public void Render_InFolderMode_UsesApplicationSpecificStartup(ApplicationKind kind, string startup)
    {
        var context = new ApplicationContext(new ApplicationSpec(kind, "Orders"), "Orders", "App.Orders", null, null, null)
        {
            LayeringMode = LayeringMode.Folder
        };

        var files = ApplicationTemplates.Render(context);

        files.Should().ContainKey($"Composition/{startup}.cs");
        const string entryPoint = "EntryPoint";
        files[$"{entryPoint}.cs"].Should().Contain(startup);
        files["Orders.csproj"].Should().Contain($"<StartupObject>App.Orders.{entryPoint}</StartupObject>");
    }

    [Theory]
    [InlineData(ApplicationKind.Ui)]
    [InlineData(ApplicationKind.Api)]
    public void RenderWeb_WithoutContainer_GeneratesASingleLocalEntryPoint(ApplicationKind kind)
    {
        var app = new ApplicationSpec(kind, "Admin");
        var context = new ApplicationContext(app, "Admin", "App.Admin", null, null, null);

        var files = ApplicationTemplates.Render(context);

        files.Keys.Where(file => file.StartsWith("EntryPoint", StringComparison.Ordinal)).Should().Equal("EntryPoint.cs");
        files["EntryPoint.cs"].Should().Contain("public static class EntryPoint")
            .And.Contain("public static void Main(string[] args) => WebAppEntryPoint.Run<Startup>(args, 5000, 5001);");
        files["Admin.csproj"].Should().Contain("<StartupObject>App.Admin.EntryPoint</StartupObject>");
    }

    [Theory]
    [InlineData(ApplicationKind.Ui)]
    [InlineData(ApplicationKind.Api)]
    public void RenderWeb_WithContainer_KeepsTheSingleEntryPoint(ApplicationKind kind)
    {
        var app = new ApplicationSpec(kind, "Admin") { Container = true };
        var context = new ApplicationContext(app, "Admin", "App.Admin", null, null, null);

        var files = ApplicationTemplates.Render(context);

        files.Keys.Where(file => file.StartsWith("EntryPoint", StringComparison.Ordinal)).Should().Equal("EntryPoint.cs");
        files["EntryPoint.cs"].Should().Contain("WebAppEntryPoint.Run<Startup>(args, 5000, 5001);")
            .And.Contain("RUNTIME_HOST");
    }

    [Fact]
    public void RenderUi_SignsInLocallyAgainstAFakeAuthService()
    {
        var context = new ApplicationContext(new ApplicationSpec(ApplicationKind.Ui, "Admin"), "Admin", "App.Admin", null, (5002, 5003), null);

        var files = ApplicationTemplates.Render(context);

        files["Infrastructure/FakeAuth/FakeAuthEndpointRouteBuilderExtension.cs"].Should()
            .Contain("new(\"https://localhost:5003/fake/auth/\")").And.Contain("you are responsible for implementing your own");
        files["Composition/Startup.cs"].Should().Contain(".MapFakeAuthEndpoints()")
            .And.Contain("? FakeAuthEndpointRouteBuilderExtension.BaseUrl")
            .And.Contain(": settings.AuthServiceBaseUrl");
    }

    [Fact]
    public void RenderUi_MapsTheBlazorAppOfItsTemplateNamespace()
    {
        var context = new ApplicationContext(new ApplicationSpec(ApplicationKind.Ui, "Admin"), "Admin", "App.Admin", null, null, null)
        {
            LayeringMode = LayeringMode.Folder
        };

        ApplicationTemplates.Render(context)["Composition/AdminStartup.cs"]
            .Should().Contain("MapToolkitUiComponents<Template.App>()");
    }

    [Fact]
    public void RenderWeb_OnlyGeneratesChosenOptionalHosts()
    {
        var app = new ApplicationSpec(ApplicationKind.Api, "Orders") { Container = true, ApiLambda = true };
        var context = new ApplicationContext(app, "Orders", "App.Orders", null, null, null);

        var files = ApplicationTemplates.Render(context);

        files.Should().ContainKeys("EntryPoint.cs", "EntryPointLambda.cs", "Composition/Startup.cs").And.NotContainKey("EntryPointLambdaStreaming.cs");
        files["EntryPoint.cs"].Should().Contain("RUNTIME_HOST");
        files["EntryPointLambda.cs"].Should().Contain("public sealed class EntryPointLambda : AwsWebAppMultiTriggerEntryPointBase<Startup>")
            .And.Contain("using Anarchy.Toolkit.Runtime.Web.Aws;");
        ApplicationTemplates.Render(context with { App = app with { Container = false, ApiLambda = false } })
            .Should().NotContainKeys("EntryPointLambda.cs", "EntryPointLambdaStreaming.cs");
    }

    [Theory]
    [InlineData(ApplicationKind.Api, true, false, true)]
    [InlineData(ApplicationKind.Job, false, true, true)]
    [InlineData(ApplicationKind.Api, false, false, false)]
    [InlineData(ApplicationKind.Job, false, false, false)]
    public void Render_EmitsAwsProjectTypeOnlyForLambdaApplications(ApplicationKind kind, bool apiLambda, bool eventLambda, bool expected)
    {
        var app = new ApplicationSpec(kind, "Orders") { ApiLambda = apiLambda, EventLambda = eventLambda };
        var context = new ApplicationContext(app, "Orders", "App.Orders", null, null, null);

        var project = ApplicationTemplates.Render(context)["Orders.csproj"];

        project.Contains("<AWSProjectType>Lambda</AWSProjectType>", StringComparison.Ordinal).Should().Be(expected);
    }

    [Fact]
    public void SolutionDirectoryBuildProps_KeepsAdvisoriesWarningsAndImportsTheOptionalLocalProps()
    {
        var props = TemplateFiles.Render("Solution/Directory.Build.props");

        props.Should().Contain("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>")
            .And.Contain("<WarningsNotAsErrors>$(WarningsNotAsErrors);NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>")
            .And.Contain("""<Import Project="Directory.Build.local.props" Condition="Exists('$(MSBuildThisFileDirectory)Directory.Build.local.props')" />""");
    }

    [Fact]
    public void RenderApi_EnablesSwaggerUnlessLeftOut()
    {
        var app = new ApplicationSpec(ApplicationKind.Api, "Orders");
        var context = new ApplicationContext(app, "Orders", "App.Orders", "2.0.0", null, null) { SwaggerPackageVersion = "2.3.0" };

        var files = ApplicationTemplates.Render(context);
        var unthemed = ApplicationTemplates.Render(context with { App = app with { SwaggerTheme = false } });
        var bare = ApplicationTemplates.Render(context with { App = app with { Swagger = false } });

        files["Orders.csproj"].Should().Contain("<PackageReference Include=\"Anarchy.Toolkit.Runtime.Web.Swagger\" Version=\"2.3.0\" />");
        files["Composition/Startup.cs"].Should().Contain(".AddToolkitSwagger(ApiName, AppSettings, Environment);")
            .And.NotContain("SwaggerThemeOptions");
        unthemed["Composition/Startup.cs"].Should().Contain("using Anarchy.Toolkit.Runtime.Web.Swagger.Entity;")
            .And.Contain(".Configure<SwaggerThemeOptions>(theme => theme.Enabled = false);");
        bare["Orders.csproj"].Should().NotContain("Swagger");
        bare["Composition/Startup.cs"].Should().NotContain("Swagger");
    }

    [Theory]
    [InlineData(JobExecutionMode.Worker)]
    [InlineData(JobExecutionMode.Once)]
    public void RenderJob_ProvidesLocalExecutionAndOptionalScheduledLambda(JobExecutionMode mode)
    {
        var app = new ApplicationSpec(ApplicationKind.Job, "Orders") { JobMode = mode, EventLambda = true };
        var files = ApplicationTemplates.Render(new ApplicationContext(app, "Orders", "Jobs.Orders", null, null, null));

        var entryPoint = mode == JobExecutionMode.Worker ? "EntryPoint.cs" : "EntryPointLocal.cs";
        files.Should().ContainKeys(entryPoint, "EntryPointLambda.cs");
        files[entryPoint].Should().Contain(mode == JobExecutionMode.Worker ? "RunAsync()" : "job.RunAsync");
        files["EntryPointLambda.cs"].Should().Contain("LambdaJobEntryPointBase<JobStartup>").And.Contain("InvokeAsync(services =>")
            .And.Contain("AddAwsSystemsManagerParameterStore(context.HostingEnvironment");
        files.ContainsKey("Core/Service/JobWorker.cs").Should().Be(mode == JobExecutionMode.Worker);
    }

    [Theory]
    [InlineData(ApplicationKind.Api, JobExecutionMode.Worker, true, "EntryPoint.cs")]
    [InlineData(ApplicationKind.Job, JobExecutionMode.Once, false, "EntryPointLocal.cs")]
    public void RenderNonAwsApplication_DoesNotAddLambdaOrParameterStore(
        ApplicationKind kind, JobExecutionMode mode, bool container, string entryPoint)
    {
        var app = new ApplicationSpec(kind, "Orders") { JobMode = mode, Container = container };
        var files = ApplicationTemplates.Render(new ApplicationContext(app, "Orders", "App.Orders", null, null, null));

        files.Should().ContainKey(entryPoint).And.NotContainKey("EntryPointLambda.cs");
        files[entryPoint].Should().NotContain("AddAwsSystemsManagerParameterStore");
    }

    [Fact]
    public void RenderJob_UsesApplicationTelemetryForMonitoredWork()
    {
        var context = new ApplicationContext(new ApplicationSpec(ApplicationKind.Job, "Processor"), "Processor.Job", "Processor.Job",
            null, null, null);

        var files = ApplicationTemplates.Render(context);

        files["Core/Service/JobService.cs"]
            .Should().Contain("AppTelemetry telemetry").And.Contain("telemetry.MonitoredActionAsync")
            .And.NotContain("Observer");
    }

    [Fact]
    public void RenderUi_InASingleApp_PutsTheSettingsAndFakeAuthInTheLibraries()
    {
        var context = new ApplicationContext(new ApplicationSpec(ApplicationKind.Ui, "WebUi"), "WebUi", "Acme.WebUi", null, null, "../Bootstrap/Bootstrap.csproj")
        {
            LayeringMode = LayeringMode.Folder,
            Libraries = new SingleAppLibraries("Acme.Infrastructure", "Acme.Bootstrap"),
            InheritsBuildProperties = true
        };

        var files = ApplicationTemplates.Render(context);
        var libraries = ApplicationTemplates.RenderLibraries(context);

        files.Keys.Should().NotContain(key => key.Contains("AppSettings") || key.Contains("FakeAuth"));
        files["Composition/WebUiStartup.cs"].Should().Contain("using Acme.Bootstrap.Composition.DependencyInjection;")
            .And.Contain("using Acme.Infrastructure.FakeAuth;").And.Contain("ApiName => \"Web UI\"");
        files["WebUi.csproj"].Should().NotContain("<TargetFramework>").And.Contain("<!-- Local Dependencies -->")
            .And.Contain("<ProjectReference Include=\"..\\Bootstrap\\Bootstrap.csproj\" />");
        files["Template/Routes.razor"].Should().Contain("NotFoundPage=\"@typeof(GlobalNotFound)\"");
        libraries["Infrastructure"].Should().ContainKeys("Entity/Configuration/AppSettings.cs", "FakeAuth/FakeAuthEndpointRouteBuilderExtension.cs");
        libraries["Bootstrap"]["Composition/DependencyInjection/ModuleAppSettings.cs"].Should()
            .Contain("namespace Acme.Bootstrap.Composition.DependencyInjection;");
        ApplicationTemplates.LibraryPackages(context)["Bootstrap"].Should().Equal("Anarchy.Toolkit.Bootstrap", "Anarchy.Toolkit.Runtime.Web.Ui");
    }

    [Fact]
    public void RenderCli_GeneratesAnExecutableWithASampleCommand()
    {
        var app = new ApplicationSpec(ApplicationKind.Cli, "AdminTool");
        var context = new ApplicationContext(app, "AdminTool", "App.AdminTool", "3.3.0", null, null);

        var files = ApplicationTemplates.Render(context);

        files.Keys.Should().BeEquivalentTo("AdminTool.csproj", "EntryPoint.cs", "Composition/Startup.cs", "Presentation/Command/HelloCommand.cs");
        files["AdminTool.csproj"].Should().Contain("<Project Sdk=\"Microsoft.NET.Sdk\">")
            .And.Contain("<OutputType>Exe</OutputType>")
            .And.Contain("<StartupObject>App.AdminTool.EntryPoint</StartupObject>")
            .And.Contain("<PackageReference Include=\"Anarchy.Toolkit.Runtime.Cli\" Version=\"3.3.0\" />")
            .And.NotContain("Swagger");
        files["EntryPoint.cs"].Should().Contain("public static Task<int> Main(string[] args) => CliEntryPoint.RunAsync<Startup>(args);");
        files["Composition/Startup.cs"].Should().Contain("public sealed class Startup : IDependencyInjectionModule")
            .And.Contain(".AddCli(new CliApplicationOptions(\"admin-tool\"))")
            .And.Contain(".AddCliCommand<HelloCommand>()");
        files["Presentation/Command/HelloCommand.cs"].Should().Contain("namespace App.AdminTool.Presentation.Command;")
            .And.Contain("public sealed class HelloCommand(IWizardPrompter prompter) : ICliCommand");
    }

    [Fact]
    public void RenderCli_InASingleApp_KeepsEverythingInTheApplication()
    {
        var context = new ApplicationContext(new ApplicationSpec(ApplicationKind.Cli, "Cli"), "Cli", "Acme.Cli", null, null, "../Bootstrap/Bootstrap.csproj")
        {
            LayeringMode = LayeringMode.Folder,
            Libraries = new SingleAppLibraries("Acme.Infrastructure", "Acme.Bootstrap")
        };

        ApplicationTemplates.RenderLibraries(context).Should().BeEmpty();
        ApplicationTemplates.Render(context)["Cli.csproj"].Should().Contain("<ProjectReference Include=\"..\\Bootstrap\\Bootstrap.csproj\" />");
        ApplicationTemplates.ApplicationReadme(context, SolutionLayoutPresets.Create(SolutionLayoutPreset.SingleApp, ApplicationKind.Cli)).Should().Contain("Anarchy.Toolkit.Runtime.Cli")
            .And.Contain("AddCliCommand").And.Contain("`Presentation/Command/`").And.NotContain("AddSerilogTelemetry");
    }

    [Fact]
    public void LibraryReadme_ExplainsTheLayerAndItsNeighbours()
    {
        var readme = ApplicationTemplates.LibraryReadme("Infrastructure", "Infrastructure", ["Core", "Infrastructure", "Bootstrap", "Runtime"]);

        readme.Should().StartWith("# Infrastructure").And.Contain("it may reference `Core`")
            .And.Contain("`Bootstrap`, `Runtime` may reference it").And.Contain(ApplicationTemplates.DocumentationUrl);
    }
}
